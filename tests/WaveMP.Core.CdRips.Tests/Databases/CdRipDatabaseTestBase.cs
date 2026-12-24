using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using WaveMP.Core.Caching.Extensions;
using WaveMP.Core.CdRips.Extensions;
using WaveMP.Core.CdRips.Processing;
using WaveMP.Core.CdRips.Services;
using WaveMP.Core.Images.Extensions;
using WaveMP.Core.Imports.Extensions;
using WaveMP.Core.Imports.Notifications;
using WaveMP.Core.Imports.Pipelines;
using WaveMP.Core.Jobs.Extensions;
using WaveMP.Core.Jobs.Services;
using WaveMP.Core.Library.Extensions;
using WaveMP.Core.Metadata.Extensions;
using WaveMP.Core.OnlineMetadata.Clients;
using WaveMP.Core.OnlineMetadata.Covers;
using WaveMP.Core.OnlineMetadata.Searches;
using WaveMP.Core.OnlineMetadata.Updates;
using WaveMP.Core.Organizing.Extensions;
using WaveMP.Core.Organizing.Files;
using WaveMP.Core.Scanning.Extensions;
using WaveMP.Core.Settings.Extensions;
using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Settings.Services;
using WaveMP.Core.Transcoding.Extensions;
using WaveMP.Core.Trash.Extensions;
using WaveMP.Data;
using WaveMP.Data.Entities;
using WaveMP.Data.Extensions;
using WaveMP.Testing.Databases;
using WaveMP.Testing.Files;
using WaveMP.Testing.Media;

namespace WaveMP.Core.CdRips.Tests.Databases;

/// <summary>
/// The ripped CDs with their real services against a real PostgreSQL database: a temporary media folder (the first
/// media source), a temporary data folder with the folders of the rips and of the import pipeline, ffmpeg and ffprobe
/// for the synthetic WAV files, the real import pipeline and the real covers of the library. MusicBrainz and the Cover
/// Art Archive are substitutes that know no disc and no cover unless a test answers otherwise; nothing leaves the
/// process. The workers do not run, the tests run the steps themselves.
/// </summary>
[Category("Integration")]
public abstract class CdRipDatabaseTestBase
{
    private TestDatabase _database = null!;

    protected abstract string DatabaseName { get; }

    protected TemporaryDirectory Media { get; private set; } = null!;

    protected TemporaryDirectory Data { get; private set; } = null!;

    protected ServiceProvider Services { get; private set; } = null!;

    protected DateTimeOffset Now { get; set; } = new(2026, 12, 24, 10, 0, 0, TimeSpan.Zero);

    protected IMusicBrainzClient MusicBrainz { get; } = Substitute.For<IMusicBrainzClient>();

    protected IReleaseCoverDownloader Covers { get; } = Substitute.For<IReleaseCoverDownloader>();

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
                "TRUNCATE cd_rips, cd_rip_tracks, import_items, covers, online_covers, media_files, tracks, albums, "
                + "artists RESTART IDENTITY CASCADE");
        }

        Media = new TemporaryDirectory();
        Data = new TemporaryDirectory();
        MusicBrainz.ClearReceivedCalls();
        MusicBrainz.LookUpDiscAsync(default!, default!, default)
            .ReturnsForAnyArgs(OnlineResponse<IReadOnlyList<MusicBrainzDiscRelease>>.Found([]));
        Covers.ClearReceivedCalls();
        Covers.DownloadAsync(default, default)
            .ReturnsForAnyArgs(new ReleaseCoverDownload(null, OnlineApplyError.CoverNotFound));
        Services = CreateServices();
        await using AsyncServiceScope scope = Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IOrganizingSettingsService>().UpdateAsync(
            new UpdateOrganizingSettingsCommand(OrganizingSettings.DefaultLayoutTemplate));
    }

    [TearDown]
    public async Task TearDownLibrary()
    {
        await Services.DisposeAsync();
        Media.Dispose();
        Data.Dispose();
    }

    protected WaveMpDbContext CreateDbContext()
    {
        return _database.CreateDbContext();
    }

    protected async Task<T> InScopeAsync<T>(Func<IServiceProvider, Task<T>> action)
    {
        await using AsyncServiceScope scope = Services.CreateAsyncScope();
        return await action(scope.ServiceProvider);
    }

    protected async Task InScopeAsync(Func<IServiceProvider, Task> action)
    {
        await using AsyncServiceScope scope = Services.CreateAsyncScope();
        await action(scope.ServiceProvider);
    }

    /// <summary>
    /// Adds a profile, since every rip belongs to one.
    /// </summary>
    protected async Task<Guid> AddUserAsync()
    {
        string name = "Ripper " + Guid.NewGuid().ToString("N")[..12];
        User user = new()
        {
            Id = Guid.CreateVersion7(),
            Name = name,
            NormalizedName = name.ToUpperInvariant(),
            Initials = "R",
            Color = "#123456",
            Role = UserRole.User,
            IsBuiltIn = false,
            CanImportFiles = true,
            CreatedAt = Now,
        };
        await using WaveMpDbContext dbContext = CreateDbContext();
        dbContext.Users.Add(user);
        await dbContext.SaveChangesAsync();
        return user.Id;
    }

    /// <summary>
    /// A WAV file with a sine tone of CD audio and the length; or other audio with <paramref name="codec"/>.
    /// </summary>
    protected async Task<string> CreateWaveAsync(string name, double seconds, params string[] codec)
    {
        string path = Path.Combine(Data.Path, "sources", name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string duration = seconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
        string[] audio = codec.Length > 0 ? codec : ["-ac", "2", "-c:a", "pcm_s16le"];
        await FfmpegTool.RunAsync(
            ["-f", "lavfi", "-i", $"sine=frequency=440:sample_rate=44100:duration={duration}", .. audio, path]);
        return path;
    }

    protected async Task<CdRipUploadResult> UploadAsync(Guid ripId, Guid userId, int number, string path)
    {
        await using FileStream content = File.OpenRead(path);
        return await InScopeAsync(services => services.GetRequiredService<ICdRipService>()
            .UploadTrackAsync(ripId, new CdRipViewer(userId, IsAdmin: false), number, content));
    }

    protected Task ProcessNextAsync()
    {
        return InScopeAsync(services => services.GetRequiredService<ICdRipProcessor>().ProcessNextAsync());
    }

    protected Task<bool> FinishAsync()
    {
        return InScopeAsync(services => services.GetRequiredService<ICdRipProcessor>().FinishImportedAsync());
    }

    /// <summary>
    /// Runs the import pipeline for the import.
    /// </summary>
    protected Task ImportAsync(Guid importId)
    {
        return InScopeAsync(services => services.GetRequiredService<IImportPipeline>().ProcessAsync(importId));
    }

    protected async Task<CdRip> FindAsync(Guid id)
    {
        await using WaveMpDbContext dbContext = CreateDbContext();
        CdRip rip = await dbContext.CdRips.AsNoTracking()
            .Include(entry => entry.Tracks)
            .FirstAsync(entry => entry.Id == id);
        rip.Tracks.Sort((left, right) => left.Number.CompareTo(right.Number));
        return rip;
    }

    private ServiceProvider CreateServices()
    {
        Dictionary<string, string?> settings = TestDatabaseSettings.ToConfiguration(DatabaseName);
        settings["MEDIA_PATH"] = Media.Path;
        settings["DATA_PATH"] = Data.Path;
        settings["IMPORT_PATH"] = Path.Combine(Data.Path, "import");
        settings["Metadata:FfprobePath"] = FfmpegTool.FfprobePath;
        settings["Caching:FfmpegPath"] = FfmpegTool.FfmpegPath;
        settings["Transcoding:FfmpegPath"] = FfmpegTool.FfmpegPath;
        settings["CdRips:TrackLengthTolerance"] = "00:00:00.5";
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
        services.AddWaveMpTranscoding();
        services.AddWaveMpCdRips();
        services.AddSingleton(Substitute.For<IJobService>());
        services.AddSingleton(Substitute.For<IImportNotifier>());
        services.AddSingleton(MusicBrainz);
        services.AddSingleton(Covers);
        IOnlineMetadataSearchService search = Substitute.For<IOnlineMetadataSearchService>();
        search.SearchTrackAsync(default, default)
            .ReturnsForAnyArgs(TrackSearchResult.Failure(OnlineSearchStatus.Disabled));
        services.AddSingleton(search);
        IMediaWriteProbe writeProbe = Substitute.For<IMediaWriteProbe>();
        writeProbe.Probe(Arg.Any<string>()).Returns(MediaFolderState.Writable);
        services.AddSingleton(writeProbe);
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
