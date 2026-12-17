using Microsoft.Extensions.Logging;
using WaveMP.Core.Metadata.Sources;
using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Settings.Snapshots;
using WaveMP.Core.Trash.Files;
using WaveMP.Data.Entities;
using WaveMP.Data.Queries;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Trash.Services;

internal sealed class TrashService(
    ITrashedFileRepository repository,
    IMediaSourceCatalog sources,
    ISettingsSnapshot<TrashSettings> settings,
    TrashLock trashLock,
    TimeProvider timeProvider,
    ILogger<TrashService> logger) : ITrashService
{
    private static readonly EnumerationOptions _walk = new()
    {
        RecurseSubdirectories = true,
        IgnoreInaccessible = true,
        AttributesToSkip = FileAttributes.ReparsePoint,
    };

    public async Task<Page<TrashedFileItem>> ListAsync(
        TrashListRequest request,
        CancellationToken cancellationToken = default)
    {
        TrashedFileSortField sort = request.Sort ?? TrashedFileSortField.TrashedAt;
        SortDirection direction = request.Direction
            ?? (sort == TrashedFileSortField.TrashedAt ? SortDirection.Desc : SortDirection.Asc);
        Page<TrashedFile> page = await repository.ListAsync(
            new TrashedFileListQuery(request.Offset, request.Limit, sort, direction),
            cancellationToken);
        TimeSpan retention = Retention();
        return new Page<TrashedFileItem>(
            [.. page.Items.Select(file => new TrashedFileItem(
                file,
                sources.Find(file.SourceId)?.Name,
                file.TrashedAt + retention))],
            page.Offset,
            page.Limit,
            page.Total);
    }

    public async Task<TrashSummary> SummarizeAsync(CancellationToken cancellationToken = default)
    {
        TrashedFileSummary summary = await repository.SummarizeAsync(cancellationToken);
        return new TrashSummary(summary.Count, summary.TotalSize, settings.Current.RetentionDays);
    }

    public async Task<TrashRestoreStatus> RestoreAsync(Guid id, CancellationToken cancellationToken = default)
    {
        using IDisposable entered = await trashLock.EnterAsync(cancellationToken);
        if (await repository.FindAsync(id, cancellationToken) is not { } entry)
        {
            return TrashRestoreStatus.NotFound;
        }

        if (Locate(entry) is not { } located)
        {
            return TrashRestoreStatus.SourceUnavailable;
        }

        if (!File.Exists(located.TrashFullPath))
        {
            return TrashRestoreStatus.FileMissing;
        }

        if (!TrashPaths.TryResolve(located.Root, entry.OriginalPath, out string target)
            || TrashFolder.IsInside(entry.OriginalPath))
        {
            logger.LogWarning("The original path {Path} is not safe; the file stays in the trash", entry.OriginalPath);
            return TrashRestoreStatus.NotWritable;
        }

        if (File.Exists(target) || Directory.Exists(target))
        {
            return TrashRestoreStatus.TargetExists;
        }

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Move(located.TrashFullPath, target, overwrite: false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            if (File.Exists(target))
            {
                return TrashRestoreStatus.TargetExists;
            }

            logger.LogWarning(exception, "The file {Path} cannot be restored from the trash", entry.OriginalPath);
            return TrashRestoreStatus.NotWritable;
        }

        await repository.RemoveAsync([entry.Id], CancellationToken.None);
        TrashPaths.RemoveEmptyFolders(located.TrashRoot, Path.GetDirectoryName(located.TrashFullPath)!);
        logger.LogInformation("Restored {Path} from the trash", entry.OriginalPath);
        return TrashRestoreStatus.Restored;
    }

    public async Task<TrashDeleteStatus> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        using IDisposable entered = await trashLock.EnterAsync(cancellationToken);
        if (await repository.FindAsync(id, cancellationToken) is not { } entry)
        {
            return TrashDeleteStatus.NotFound;
        }

        TrashDeleteStatus status = DeleteFile(entry);
        if (status == TrashDeleteStatus.Deleted)
        {
            await repository.RemoveAsync([entry.Id], CancellationToken.None);
        }

        return status;
    }

    public async Task<TrashEmptyResult> EmptyAsync(CancellationToken cancellationToken = default)
    {
        using IDisposable entered = await trashLock.EnterAsync(cancellationToken);
        List<Guid> deleted = [];
        int failed = 0;
        foreach (TrashedFile entry in await repository.ListAllAsync(cancellationToken))
        {
            if (DeleteFile(entry) == TrashDeleteStatus.Deleted)
            {
                deleted.Add(entry.Id);
            }
            else
            {
                failed++;
            }
        }

        await repository.RemoveAsync(deleted, CancellationToken.None);
        logger.LogInformation("Emptied the trash: {Deleted} files deleted, {Failed} kept", deleted.Count, failed);
        return new TrashEmptyResult(deleted.Count, failed);
    }

    public async Task<TrashCleanupResult> CleanUpAsync(CancellationToken cancellationToken = default)
    {
        using IDisposable entered = await trashLock.EnterAsync(cancellationToken);
        DateTimeOffset now = timeProvider.GetUtcNow();
        TimeSpan retention = Retention();
        List<TrashedFile> entries = [.. await repository.ListAllAsync(cancellationToken)];

        // Files of the trash folders without an entry, e.g. after the database was restored from an older backup.
        HashSet<(Guid, string)> known = [.. entries.Select(entry => (entry.SourceId, entry.TrashPath))];
        List<TrashedFile> recorded = [];
        foreach (MediaSourceInfo source in sources.Sources.Where(source => Directory.Exists(source.RootPath)))
        {
            recorded.AddRange(FindUnrecorded(source, known, now));
        }

        await repository.AddAsync(recorded, CancellationToken.None);
        entries.AddRange(recorded);

        List<Guid> removed = [];
        int deleted = 0;
        int dropped = 0;
        int failed = 0;
        HashSet<string> trashRoots = new(StringComparer.Ordinal);
        foreach (TrashedFile entry in entries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (sources.Find(entry.SourceId) is null)
            {
                // The source was removed; its files stay in its former folder, WaveMP no longer looks after them.
                removed.Add(entry.Id);
                dropped++;
                continue;
            }

            if (Locate(entry) is not { } located)
            {
                continue;
            }

            trashRoots.Add(located.TrashRoot);
            if (!File.Exists(located.TrashFullPath))
            {
                removed.Add(entry.Id);
                dropped++;
            }
            else if (entry.TrashedAt + retention <= now)
            {
                if (DeleteFile(entry) == TrashDeleteStatus.Deleted)
                {
                    removed.Add(entry.Id);
                    deleted++;
                }
                else
                {
                    failed++;
                }
            }
        }

        await repository.RemoveAsync(removed, CancellationToken.None);
        foreach (string trashRoot in trashRoots)
        {
            RemoveEmptyFoldersBelow(trashRoot);
        }

        if (deleted + recorded.Count + dropped + failed > 0)
        {
            logger.LogInformation(
                "Cleaned up the trash: {Deleted} expired files deleted, {Recorded} files recorded, {Dropped} entries "
                + "dropped, {Failed} files could not be deleted",
                deleted,
                recorded.Count,
                dropped,
                failed);
        }

        return new TrashCleanupResult(deleted, recorded.Count, dropped, failed);
    }

    private TimeSpan Retention()
    {
        return TimeSpan.FromDays(settings.Current.RetentionDays);
    }

    /// <summary>
    /// Deletes the file of an entry for good; a file that is already gone counts as deleted.
    /// </summary>
    private TrashDeleteStatus DeleteFile(TrashedFile entry)
    {
        if (Locate(entry) is not { } located)
        {
            return TrashDeleteStatus.SourceUnavailable;
        }

        try
        {
            if (File.Exists(located.TrashFullPath))
            {
                File.Delete(located.TrashFullPath);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(exception, "The file {Path} cannot be deleted from the trash", entry.TrashPath);
            return TrashDeleteStatus.NotWritable;
        }

        TrashPaths.RemoveEmptyFolders(located.TrashRoot, Path.GetDirectoryName(located.TrashFullPath)!);
        return TrashDeleteStatus.Deleted;
    }

    /// <summary>
    /// Where the file of an entry is: <c>null</c> if its source is unknown, its folder is not there, or the path is not
    /// safe.
    /// </summary>
    private Located? Locate(TrashedFile entry)
    {
        if (sources.Find(entry.SourceId) is not { } source || !Directory.Exists(source.RootPath))
        {
            return null;
        }

        string trashRoot = TrashFolder.PathIn(source.RootPath);
        if (TrashPaths.IsLink(trashRoot)
            || !TrashPaths.TryResolve(trashRoot, entry.TrashPath, out string trashFullPath))
        {
            return null;
        }

        return new Located(source.RootPath, trashRoot, trashFullPath);
    }

    private IEnumerable<TrashedFile> FindUnrecorded(
        MediaSourceInfo source,
        HashSet<(Guid, string)> known,
        DateTimeOffset now)
    {
        string trashRoot = TrashFolder.PathIn(source.RootPath);
        if (!Directory.Exists(trashRoot) || TrashPaths.IsLink(trashRoot))
        {
            return [];
        }

        List<TrashedFile> found = [];
        try
        {
            foreach (FileInfo file in new DirectoryInfo(trashRoot).EnumerateFiles("*", _walk))
            {
                string trashPath = TrashPaths.RelativeTo(trashRoot, file.FullName);
                // Hidden names are never files of WaveMP (the scan skips them), e.g. .DS_Store of a file browser.
                if (known.Contains((source.Id, trashPath)) || file.LinkTarget is not null
                    || trashPath.Split('/').Any(name => name.StartsWith('.')))
                {
                    continue;
                }

                // Files that came without a folder of WaveMP stay the whole time from now on.
                DateTimeOffset trashedAt = TrashFolder.MoveNameOf(trashPath) is { } moveName
                    && TrashFolder.TimeOfMove(moveName) is { } time
                    ? time
                    : now;
                found.Add(new TrashedFile
                {
                    Id = Guid.CreateVersion7(now),
                    SourceId = source.Id,
                    OriginalPath = TrashFolder.OriginalPathOf(trashPath),
                    TrashPath = trashPath,
                    Size = file.Length,
                    Reason = TrashReason.Unknown,
                    TrashedAt = trashedAt,
                });
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(exception, "The trash folder {Folder} cannot be read completely", trashRoot);
        }

        return found;
    }

    /// <summary>
    /// Removes the empty folders in the trash folder and the trash folder itself if it is empty then.
    /// </summary>
    private static void RemoveEmptyFoldersBelow(string trashRoot)
    {
        if (!Directory.Exists(trashRoot))
        {
            return;
        }

        try
        {
            foreach (string folder in Directory.EnumerateDirectories(trashRoot, "*", _walk)
                .OrderByDescending(folder => folder.Length))
            {
                TrashPaths.RemoveEmptyFolders(folder, folder);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return;
        }

        TrashPaths.RemoveEmptyFolders(trashRoot, trashRoot);
    }

    private sealed record Located(string Root, string TrashRoot, string TrashFullPath);
}
