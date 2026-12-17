using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using WaveMP.Core.Caching.Extensions;
using WaveMP.Core.Images.Extensions;
using WaveMP.Core.Imports.Extensions;
using WaveMP.Core.Imports.Files;
using WaveMP.Core.Imports.Notifications;
using WaveMP.Core.Imports.Pipelines;
using WaveMP.Core.Jobs.Extensions;
using WaveMP.Core.Jobs.Services;
using WaveMP.Core.Library.Extensions;
using WaveMP.Core.Metadata.Extensions;
using WaveMP.Core.OnlineMetadata.Searches;
using WaveMP.Core.Organizing.Extensions;
using WaveMP.Core.Organizing.Files;
using WaveMP.Core.Scanning.Extensions;
using WaveMP.Core.Scanning.Plans;
using WaveMP.Core.Scanning.Scans;
using WaveMP.Core.Settings.Extensions;
using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Settings.Services;
using WaveMP.Core.Trash.Extensions;
using WaveMP.Data;
using WaveMP.Data.Entities;
using WaveMP.Data.Extensions;
using WaveMP.Data.Repositories;
using WaveMP.Testing.Databases;
using WaveMP.Testing.Files;
using WaveMP.Testing.Media;

namespace WaveMP.Core.Imports.Tests.Databases;

/// <summary>
/// The import pipeline with its real services against a real PostgreSQL database: a temporary media folder (the
/// first media source), a temporary data folder with the staging folder, ffprobe for the synthetic media made with
/// ffmpeg, and the real scan. The online search, the write probe of the media folder and the notifier are substitutes;
/// the worker does not run, the tests run the pipeline themselves.
/// </summary>
[Category("Integration")]
public abstract class ImportDatabaseTestBase
{
    private TestDatabase _database = null!;

    protected abstract string DatabaseName { get; }

    protected TemporaryDirectory Media { get; private set; } = null!;

    protected TemporaryDirectory Data { get; private set; } = null!;

    /// <summary>
    /// The watched import folder (<c>IMPORT_PATH</c>).
    /// </summary>
    protected TemporaryDirectory WatchedFolder { get; private set; } = null!;

    protected ServiceProvider Services { get; private set; } = null!;

    protected DateTimeOffset Now { get; set; } = new(2026, 12, 17, 10, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// The write probe of the media folder; writable while the folder exists.
    /// </summary>
    protected IMediaWriteProbe WriteProbe { get; } = Substitute.For<IMediaWriteProbe>();

    /// <summary>
    /// The online search; switched off unless a test answers otherwise.
    /// </summary>
    protected IOnlineMetadataSearchService Search { get; } = Substitute.For<IOnlineMetadataSearchService>();

    /// <summary>
    /// The notifier of the clients; records every change.
    /// </summary>
    protected IImportNotifier Notifier { get; } = Substitute.For<IImportNotifier>();

    [OneTimeSetUp]
    public async Task OneTimeSetUpDatabase()
    {
        _database = await TestDatabase.CreateMigratedAsync(DatabaseName);
    }

    [OneTimeTearDown]
    public async Task OneTimeTearDownDatabase()
    {
        await _database.DisposeAsync();
    }

    [SetUp]
    public async Task SetUpLibrary()
    {
        await using (WaveMpDbContext dbContext = _database.CreateDbContext())
        {
            await dbContext.Database.ExecuteSqlRawAsync(
                "TRUNCATE import_items, covers, media_files, tracks, albums, artists RESTART IDENTITY CASCADE");
        }

        Media = new TemporaryDirectory();
        Data = new TemporaryDirectory();
        WatchedFolder = new TemporaryDirectory();
        WriteProbe.ClearReceivedCalls();
        WriteProbe.Probe(Arg.Any<string>())
            .Returns(
                call => Directory.Exists(call.Arg<string>()) ? MediaFolderState.Writable : MediaFolderState.Missing);
        Search.ClearReceivedCalls();
        Search.SearchTrackAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(TrackSearchResult.Failure(OnlineSearchStatus.Disabled));
        Notifier.ClearReceivedCalls();
        Services = CreateServices();
        await using AsyncServiceScope scope = Services.CreateAsyncScope();
        // The settings are stored in the database: every test starts with the default layout template.
        await scope.ServiceProvider.GetRequiredService<IOrganizingSettingsService>().UpdateAsync(
            new UpdateOrganizingSettingsCommand(OrganizingSettings.DefaultLayoutTemplate));
        await scope.ServiceProvider.GetRequiredService<IImportFolderSettingsService>().UpdateAsync(
            new UpdateImportFolderSettingsCommand(
                Enabled: true,
                PollingIntervalSeconds: 60,
                DuplicateHandling: ImportDuplicateHandling.Review));
    }

    [TearDown]
    public async Task TearDownLibrary()
    {
        await Services.DisposeAsync();
        Media.Dispose();
        Data.Dispose();
        WatchedFolder.Dispose();
    }

    protected WaveMpDbContext CreateDbContext()
    {
        return _database.CreateDbContext();
    }

    protected ImportStaging Staging => Services.GetRequiredService<ImportStaging>();

    /// <summary>
    /// Saves the changed values of an import.
    /// </summary>
    protected Task UpdateAsync(ImportItem item)
    {
        return InScopeAsync(services => services.GetRequiredService<IImportItemRepository>().UpdateAsync(item));
    }

    protected async Task InScopeAsync(Func<IServiceProvider, Task> action)
    {
        await using AsyncServiceScope scope = Services.CreateAsyncScope();
        await action(scope.ServiceProvider);
    }

    protected async Task<T> InScopeAsync<T>(Func<IServiceProvider, Task<T>> action)
    {
        await using AsyncServiceScope scope = Services.CreateAsyncScope();
        return await action(scope.ServiceProvider);
    }

    protected async Task ScanAsync()
    {
        await using AsyncServiceScope scope = Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ILibraryScanner>().ScanAsync(ScanScope.Full, Guid.NewGuid());
    }

    /// <summary>
    /// Adds an import that waits for the pipeline with a file the test creates in the staging folder.
    /// </summary>
    protected async Task<ImportItem> StageAsync(
        string fileName,
        Func<string, Task> create,
        MediaFileKind kind = MediaFileKind.Audio,
        long? size = null)
    {
        ImportItem item = new()
        {
            Id = Guid.CreateVersion7(Now),
            Origin = ImportOrigin.Upload,
            FileName = fileName,
            Kind = kind,
            Size = 0,
            Status = ImportStatus.Queued,
            CreatedAt = Now,
            UpdatedAt = Now,
        };
        string path = Staging.PathOf(item);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await create(path);
        item.Size = size ?? new FileInfo(path).Length;
        item.ReceivedBytes = item.Size;
        await InScopeAsync(services => services.GetRequiredService<IImportItemRepository>().AddAsync(item));
        return item;
    }

    protected Task<ImportItem> StageAudioAsync(
        string fileName,
        TestTags? tags,
        AudioFormat format = AudioFormat.Mp3,
        int durationSeconds = 1)
    {
        return StageAsync(
            fileName,
            path => TestMediaGenerator.CreateAudioAsync(path, format, tags, durationSeconds: durationSeconds));
    }

    protected async Task<ImportItem> ProcessAsync(ImportItem item)
    {
        await using (AsyncServiceScope scope = Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<IImportPipeline>().ProcessAsync(item.Id);
        }

        return (await FindAsync(item.Id))!;
    }

    /// <summary>
    /// Adds a profile, since every upload belongs to one.
    /// </summary>
    protected async Task<Guid> AddUserAsync(UserRole role = UserRole.User)
    {
        string name = "Importer " + Guid.NewGuid().ToString("N")[..12];
        User user = new()
        {
            Id = Guid.CreateVersion7(),
            Name = name,
            NormalizedName = name.ToUpperInvariant(),
            Initials = "I",
            Color = "#123456",
            Role = role,
            IsBuiltIn = false,
            CanImportFiles = true,
            CreatedAt = Now,
        };
        await using WaveMpDbContext dbContext = CreateDbContext();
        dbContext.Users.Add(user);
        await dbContext.SaveChangesAsync();
        return user.Id;
    }

    protected async Task<ImportItem?> FindAsync(Guid id)
    {
        return await InScopeAsync(services => services.GetRequiredService<IImportItemRepository>().FindAsync(id));
    }

    protected async Task<Track?> TrackAsync(Guid? id)
    {
        await using WaveMpDbContext dbContext = CreateDbContext();
        return await dbContext.Tracks.AsNoTracking().FirstOrDefaultAsync(track => track.Id == id);
    }

    private ServiceProvider CreateServices()
    {
        Dictionary<string, string?> settings = TestDatabaseSettings.ToConfiguration(DatabaseName);
        settings["MEDIA_PATH"] = Media.Path;
        settings["DATA_PATH"] = Data.Path;
        settings["IMPORT_PATH"] = WatchedFolder.Path;
        settings["Metadata:FfprobePath"] = FfmpegTool.FfprobePath;
        settings["Caching:FfmpegPath"] = FfmpegTool.FfmpegPath;
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();

        ServiceCollection services = new();
        services.AddSingleton(configuration);
        services.AddLogging();
        services.AddSingleton<TimeProvider>(new TestClock(() => Now));
        services.AddWaveMpData();
        services.AddWaveMpSettings();
        services.AddWaveMpMetadata();
        services.AddWaveMpJobs();
        services.AddWaveMpScanning();
        services.AddWaveMpLibrary();
        services.AddWaveMpCaching();
        services.AddWaveMpTrash();
        services.AddWaveMpLibraryImages();
        services.AddWaveMpOrganizing();
        services.AddWaveMpImports();
        services.AddSingleton(WriteProbe);
        services.AddSingleton(Substitute.For<IJobService>());
        services.AddScoped(_ => Search);
        services.AddSingleton(Notifier);
        return services.BuildServiceProvider();
    }

    /// <summary>
    /// The system clock with a time the test sets; timers keep working.
    /// </summary>
    private sealed class TestClock(Func<DateTimeOffset> now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow()
        {
            return now();
        }
    }
}
