using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WaveMP.Core.Imports.Options;
using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Settings.Handlers;
using WaveMP.Core.Settings.Snapshots;

namespace WaveMP.Core.Imports.Folders;

/// <summary>
/// Watches the import folder and hands its complete files to the import pipeline. It looks into the folder after the
/// polling interval of the settings, and earlier when the file system reports a change (events are unreliable on
/// network shares, so the polling always stays). A file is taken once its size and time of change stayed the same for
/// the settle time; while a file waits for that, the watcher looks again as soon as it may have settled. Switched on and
/// off by the settings of the import folder; a missing or read-only folder is reported and looked at again after the
/// interval.
/// </summary>
public sealed class ImportFolderWatcher(
    ImportFolder folder,
    ISettingsSnapshot<ImportFolderSettings> settings,
    IServiceScopeFactory scopeFactory,
    IOptions<ImportOptions> options,
    TimeProvider timeProvider,
    ILogger<ImportFolderWatcher> logger) : BackgroundService, ISettingsChangeHandler<ImportFolderSettings>
{
    /// <summary>
    /// Shortest wait between two looks, so a burst of file system events does not keep the processor busy.
    /// </summary>
    private static readonly TimeSpan _minWait = TimeSpan.FromMilliseconds(500);

    private readonly SemaphoreSlim _wake = new(0, 1);
    private readonly Lock _lock = new();
    private readonly SettledFileTracker _tracker = new(options.Value.FolderSettleTime);
    private FileSystemWatcher? _events;
    private ImportFolderWatch _status = new(ImportFolderState.Disabled, false, null);

    /// <summary>
    /// The state of the import folder after the last look.
    /// </summary>
    public ImportFolderWatch Status
    {
        get
        {
            lock (_lock)
            {
                return _status;
            }
        }
    }

    /// <summary>
    /// Looks into the import folder at once, e.g. because the admin asked for it.
    /// </summary>
    public void RequestCheck()
    {
        try
        {
            _wake.Release();
        }
        catch (SemaphoreFullException)
        {
            // Already woken.
        }
        catch (ObjectDisposedException)
        {
            // Shutting down.
        }
    }

    public ValueTask OnSettingsChangedAsync(
        ImportFolderSettings previous,
        ImportFolderSettings current,
        CancellationToken cancellationToken)
    {
        RequestCheck();
        return ValueTask.CompletedTask;
    }

    public override void Dispose()
    {
        StopEvents();
        base.Dispose();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            if (options.Value.StartupDelay > TimeSpan.Zero)
            {
                await Task.Delay(options.Value.StartupDelay, timeProvider, stoppingToken);
            }

            while (!stoppingToken.IsCancellationRequested)
            {
                TimeSpan wait;
                try
                {
                    wait = await CheckAsync(stoppingToken);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    logger.LogError(exception, "The import folder could not be checked");
                    wait = PollingInterval();
                }

                await _wake.WaitAsync(wait, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Shutting down.
        }
        finally
        {
            StopEvents();
        }
    }

    /// <summary>
    /// Looks into the import folder once: hands the files that settled to the pipeline and returns the time until the
    /// next look.
    /// </summary>
    internal async Task<TimeSpan> CheckAsync(CancellationToken cancellationToken = default)
    {
        TimeSpan interval = PollingInterval();
        if (!settings.Current.Enabled)
        {
            Pause(ImportFolderState.Disabled);
            return interval;
        }

        ImportFolderState state = folder.Probe();
        if (state != ImportFolderState.Watching)
        {
            Pause(state);
            return interval;
        }

        bool events = StartEvents();
        DateTimeOffset now = timeProvider.GetUtcNow();
        IReadOnlyList<ImportFolderFile> settled = _tracker.Observe(folder.ListFiles(), now);
        if (settled.Count > 0)
        {
            try
            {
                await using AsyncServiceScope scope = scopeFactory.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<ImportFolderIntake>()
                    .TakeAsync(settled, cancellationToken);
            }
            catch
            {
                // Nothing of them is lost: they are handed out again at the next look.
                foreach (ImportFolderFile file in settled)
                {
                    _tracker.Retry(file.RelativePath);
                }

                throw;
            }
        }

        lock (_lock)
        {
            _status = new ImportFolderWatch(ImportFolderState.Watching, events, now);
        }

        if (_tracker.NextDue() is not { } due)
        {
            return interval;
        }

        TimeSpan untilDue = due - timeProvider.GetUtcNow();
        return untilDue < _minWait ? _minWait : untilDue < interval ? untilDue : interval;
    }

    private TimeSpan PollingInterval()
    {
        return TimeSpan.FromSeconds(Math.Max(1, settings.Current.PollingIntervalSeconds));
    }

    private void Pause(ImportFolderState state)
    {
        StopEvents();
        _tracker.Clear();
        lock (_lock)
        {
            if (_status.State != state)
            {
                logger.LogInformation("The import folder {Folder} is {State}", folder.RootPath, state);
            }

            DateTimeOffset? lastCheckedAt = state == ImportFolderState.Disabled ? null : _status.LastCheckedAt;
            _status = new ImportFolderWatch(state, false, lastCheckedAt);
        }
    }

    /// <summary>
    /// Starts the file system events of the folder if they do not run yet. Returns whether they run.
    /// </summary>
    private bool StartEvents()
    {
        lock (_lock)
        {
            if (_events is not null)
            {
                return true;
            }
        }

        FileSystemWatcher? watcher = null;
        try
        {
            watcher = new FileSystemWatcher(folder.RootPath)
            {
                IncludeSubdirectories = true,
                NotifyFilter = NotifyFilters.FileName
                    | NotifyFilters.DirectoryName
                    | NotifyFilters.LastWrite
                    | NotifyFilters.Size,
                InternalBufferSize = 64 * 1024,
            };
            watcher.Created += (_, change) => OnChanged(change.FullPath);
            watcher.Changed += (_, change) => OnChanged(change.FullPath);
            watcher.Renamed += (_, change) => OnChanged(change.FullPath);
            // A full buffer loses events; the next look finds every file anyway.
            watcher.Error += (_, _) => RequestCheck();
            watcher.EnableRaisingEvents = true;
            logger.LogInformation("Watching the import folder {Folder} for new files", folder.RootPath);
        }
        catch (Exception exception) when (exception is IOException
            or ArgumentException
            or UnauthorizedAccessException
            or PlatformNotSupportedException)
        {
            // E.g. the inotify limits of Linux; the polling still finds the files.
            logger.LogWarning(
                exception,
                "The file system events of the import folder {Folder} are not available; it is polled only",
                folder.RootPath);
            watcher?.Dispose();
            return false;
        }

        lock (_lock)
        {
            _events = watcher;
        }

        return true;
    }

    private void StopEvents()
    {
        FileSystemWatcher? watcher;
        lock (_lock)
        {
            watcher = _events;
            _events = null;
        }

        watcher?.Dispose();
    }

    private void OnChanged(string fullPath)
    {
        string relative = Path.GetRelativePath(folder.RootPath, fullPath).Replace(Path.DirectorySeparatorChar, '/');
        if (relative.StartsWith("..", StringComparison.Ordinal) || ImportFolder.IsIgnored(relative))
        {
            // E.g. the check of the write access, a hidden file, or a file put into _failed.
            return;
        }

        RequestCheck();
    }
}

