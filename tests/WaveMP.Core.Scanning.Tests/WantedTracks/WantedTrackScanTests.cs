using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using WaveMP.Core.Jobs.Extensions;
using WaveMP.Core.Metadata.Extensions;
using WaveMP.Core.Scanning.Extensions;
using WaveMP.Core.Scanning.Plans;
using WaveMP.Core.Scanning.Scans;
using WaveMP.Core.Settings.Extensions;
using WaveMP.Data;
using WaveMP.Data.Entities;
using WaveMP.Data.Extensions;
using WaveMP.Data.Projections;
using WaveMP.Data.Repositories;
using WaveMP.Data.Texts;
using WaveMP.Testing.Databases;
using WaveMP.Testing.Files;
using WaveMP.Testing.Media;

namespace WaveMP.Core.Scanning.Tests.WantedTracks;

/// <summary>
/// Scans synthetic media created with ffmpeg into a real PostgreSQL database while playlists want songs without file:
/// a file of a wanted song is attached to it and keeps its id, a similar file is only a possible match, and the
/// songs of the library stay exactly as a scan without wanted songs would write them.
/// </summary>
[TestFixture]
[Category("Integration")]
public class WantedTrackScanTests
{
    private const string DatabaseName = "wavemp_tests_scanning_wanted_tracks";
    private static readonly DateTimeOffset _time = new(2026, 12, 8, 14, 0, 0, TimeSpan.Zero);

    private TestDatabase _database = null!;
    private TemporaryDirectory _media = null!;
    private ServiceProvider _services = null!;
    private User _user = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        _database = await TestDatabase.CreateMigratedAsync(DatabaseName);
    }

    [OneTimeTearDown]
    public async Task OneTimeTearDown()
    {
        await _database.DisposeAsync();
    }

    [SetUp]
    public async Task SetUp()
    {
        await using (WaveMpDbContext dbContext = _database.CreateDbContext())
        {
            await dbContext.Database.ExecuteSqlRawAsync(
                "TRUNCATE covers, media_files, tracks, albums, artists, wanted_tracks, playlists RESTART IDENTITY "
                + "CASCADE");
            await dbContext.Users.Where(user => !user.IsBuiltIn).ExecuteDeleteAsync();
            _user = new User
            {
                Id = Guid.CreateVersion7(),
                Name = "Anna",
                NormalizedName = "ANNA",
                Initials = "A",
                Color = "#336699",
                Role = UserRole.User,
                IsBuiltIn = false,
                CreatedAt = _time,
            };
            dbContext.Users.Add(_user);
            await dbContext.SaveChangesAsync();
        }

        _media = new TemporaryDirectory();
        _services = CreateServices(_media.Path);
    }

    [TearDown]
    public async Task TearDown()
    {
        await _services.DisposeAsync();
        _media.Dispose();
    }

    [Test]
    public async Task Scan_FileOfAWantedSong_TrackKeepsTheIdOfTheWantedSongAndTakesOverItsEntries()
    {
        WantedTrack wanted = Wanted("Blood in the Cut", "K.Flay", "Solutions");
        Guid playlistId = await ImportAsync(wanted, withLibraryTrack: false);
        await AudioAsync("K.Flay/Solutions/01 - Blood in the Cut.mp3", "Blood In The Cut", "K Flay", "Solutions");
        await AudioAsync("K.Flay/Solutions/02 - Other.mp3", "Other", "K Flay", "Solutions");

        await ScanAsync();

        await using WaveMpDbContext dbContext = _database.CreateDbContext();
        Track track = await dbContext.Tracks.SingleAsync(candidate => candidate.Title == "Blood In The Cut");
        track.Id.Should().Be(wanted.Id);
        (await EntriesAsync(dbContext, playlistId)).Should().Equal((wanted.Id, null));
        (await dbContext.WantedTracks.CountAsync()).Should().Be(0);
        (await dbContext.Tracks.CountAsync()).Should().Be(2);

        // A later scan finds the same file and changes nothing: no second track, the entry stays.
        File.SetLastWriteTimeUtc(
            _media.Combine("K.Flay/Solutions/01 - Blood in the Cut.mp3"),
            DateTime.UtcNow.AddMinutes(1));
        await ScanAsync();
        (await dbContext.Tracks.CountAsync()).Should().Be(2);
        (await dbContext.Tracks.AnyAsync(candidate => candidate.Id == wanted.Id)).Should().BeTrue();
        (await EntriesAsync(dbContext, playlistId)).Should().Equal((wanted.Id, null));
    }

    [Test]
    public async Task Scan_TwoFilesOfTheSameWantedSong_OnlyOneTrackGetsItsId()
    {
        WantedTrack wanted = Wanted("Twice", "Alpha Band", null);
        Guid playlistId = await ImportAsync(wanted, withLibraryTrack: false);
        await AudioAsync("Alpha Band/One/Twice.mp3", "Twice", "Alpha Band", "One");
        await AudioAsync("Alpha Band/Two/Twice.mp3", "Twice", "Alpha Band", "Two");

        await ScanAsync();

        await using WaveMpDbContext dbContext = _database.CreateDbContext();
        List<Guid> ids = await dbContext.Tracks.Select(track => track.Id).ToListAsync();
        ids.Should().HaveCount(2).And.Contain(wanted.Id);
        (await EntriesAsync(dbContext, playlistId)).Should().Equal((wanted.Id, null));
        (await dbContext.WantedTracks.CountAsync()).Should().Be(0);
    }

    [Test]
    public async Task Scan_SimilarFile_IsOnlyAPossibleMatchAndAnEditThatMakesItTheSongAttachesIt()
    {
        WantedTrack wanted = Wanted("Fixed Title", "Alpha Band", null);
        Guid playlistId = await ImportAsync(wanted, withLibraryTrack: true);
        const string Path = "Alpha Band/Single/Fixd Title.mp3";
        await AudioAsync(Path, "Fixd Title", "Alpha Band", "Single");

        await ScanAsync();

        await using WaveMpDbContext dbContext = _database.CreateDbContext();
        Track similar = await dbContext.Tracks.SingleAsync(track => track.Title == "Fixd Title");
        similar.Id.Should().NotBe(wanted.Id);
        (await dbContext.WantedTrackMatches.SingleAsync()).Should()
            .BeEquivalentTo(new
            {
                WantedTrackId = wanted.Id,
                TrackId = similar.Id,
                DismissedAt = (DateTimeOffset?)null,
            });
        (await EntriesAsync(dbContext, playlistId)).Should().ContainSingle(entry => entry.WantedTrackId == wanted.Id);

        // The admin corrects the title; the folder is read again and the song is compared once more.
        await AudioAsync(Path, "Fixed Title", "Alpha Band", "Single");
        File.SetLastWriteTimeUtc(_media.Combine(Path), DateTime.UtcNow.AddMinutes(1));
        await using (AsyncServiceScope scope = _services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<ILibraryScanner>()
                .RefreshFolderAsync(MediaSource.DefaultId, "Alpha Band/Single", ["Fixd Title.mp3"]);
        }

        (await EntriesAsync(dbContext, playlistId)).Select(entry => entry.TrackId).Should()
            .Contain(similar.Id).And.OnlyHaveUniqueItems();
        (await dbContext.WantedTracks.CountAsync()).Should().Be(0);
        (await dbContext.WantedTrackMatches.CountAsync()).Should().Be(0);
    }

    [Test]
    public async Task Scan_FileOfASongMarkedAsWillNotBeAdded_IsStillAttached()
    {
        WantedTrack wanted = Wanted("Declined Song", "Beta Singer", null);
        wanted.DeclinedAt = _time;
        Guid playlistId = await ImportAsync(wanted, withLibraryTrack: false);
        await AudioAsync("Beta Singer/Declined Song.mp3", "Declined Song", "Beta Singer", null);

        await ScanAsync();

        await using WaveMpDbContext dbContext = _database.CreateDbContext();
        (await EntriesAsync(dbContext, playlistId)).Should().Equal((wanted.Id, null));
        (await dbContext.Tracks.SingleAsync()).Id.Should().Be(wanted.Id);
    }

    [Test]
    public async Task FullScan_SongTheLibraryHadAlready_TakesOverTheEntriesWithoutChangingTheTrack()
    {
        await AudioAsync("Gamma/Known.mp3", "Known", "Gamma", null);
        await ScanAsync();
        await using WaveMpDbContext dbContext = _database.CreateDbContext();
        Track known = await dbContext.Tracks.AsNoTracking().SingleAsync();

        // E.g. imported while a scan stopped before it linked the song.
        WantedTrack wanted = Wanted("Known", "Gamma", null);
        Guid playlistId = await ImportAsync(wanted, withLibraryTrack: false);
        await ScanAsync(ScanScope.Full);

        (await EntriesAsync(dbContext, playlistId)).Should().Equal((known.Id, null));
        Track after = await dbContext.Tracks.AsNoTracking().SingleAsync();
        after.Should().BeEquivalentTo(known, options => options.Excluding(track => track.UpdatedAt));
        (await dbContext.WantedTracks.CountAsync()).Should().Be(0);
    }

    [Test]
    public async Task Link_ProblemOfTheRepository_NeverFailsTheScan()
    {
        WantedTrack wanted = Wanted("Unlinked", "Delta", null);
        await ImportAsync(wanted, withLibraryTrack: false);
        await AudioAsync("Delta/Unlinked.mp3", "Unlinked", "Delta", null);
        // Like a database that is gone for a moment while the scan links the songs.
        IWantedTrackRepository failing = Substitute.For<IWantedTrackRepository>();
        failing.ListOpenAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromException<IReadOnlyList<WantedTrackRow>>(new InvalidOperationException("Gone.")));
        failing.AttachTracksWithTheirIdsAsync(Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<int>(new InvalidOperationException("Gone.")));
        await using ServiceProvider broken = CreateServices(
            _media.Path,
            services => services.AddScoped(_ => failing));

        await using (AsyncServiceScope scope = broken.CreateAsyncScope())
        {
            ScanResult result = await scope.ServiceProvider.GetRequiredService<ILibraryScanner>()
                .ScanAsync(ScanScope.Full, Guid.NewGuid());
            result.Statistics.TracksAdded.Should().Be(1);
        }

        await using WaveMpDbContext dbContext = _database.CreateDbContext();
        (await dbContext.Tracks.SingleAsync()).Id.Should().NotBe(wanted.Id);

        // The next scan without the problem attaches the song.
        await ScanAsync(ScanScope.Full);
        (await dbContext.WantedTracks.CountAsync()).Should().Be(0);
    }

    private async Task<Guid> ImportAsync(WantedTrack wanted, bool withLibraryTrack)
    {
        await using WaveMpDbContext dbContext = _database.CreateDbContext();
        Guid? libraryTrack = withLibraryTrack
            ? await dbContext.Tracks.Select(track => (Guid?)track.Id).FirstOrDefaultAsync()
            : null;
        Playlist playlist = new()
        {
            Id = Guid.CreateVersion7(),
            UserId = _user.Id,
            Name = "Imported",
            NormalizedName = "IMPORTED",
            CreatedAt = _time,
            UpdatedAt = _time,
        };
        List<PlaylistImportEntry> entries = [new(null, wanted.Id)];
        if (libraryTrack is { } trackId)
        {
            entries.Add(new PlaylistImportEntry(trackId, null));
        }

        await using AsyncServiceScope scope = _services.CreateAsyncScope();
        PlaylistEntryChange change = await scope.ServiceProvider.GetRequiredService<IPlaylistRepository>()
            .CreateImportedAsync(
                [new PlaylistImport(playlist, entries)],
                [wanted]);
        change.Status.Should().Be(PlaylistEntryChangeStatus.Done);
        return playlist.Id;
    }

    private static async Task<List<(Guid? TrackId, Guid? WantedTrackId)>> EntriesAsync(
        WaveMpDbContext dbContext,
        Guid playlistId)
    {
        var entries = await dbContext.PlaylistEntries.AsNoTracking()
            .Where(entry => entry.PlaylistId == playlistId)
            .OrderBy(entry => entry.Position)
            .Select(entry => new { entry.TrackId, entry.WantedTrackId })
            .ToListAsync();
        return [.. entries.Select(entry => (entry.TrackId, entry.WantedTrackId))];
    }

    private static WantedTrack Wanted(string title, string artist, string? album)
    {
        return new WantedTrack
        {
            Id = Guid.CreateVersion7(),
            Title = title,
            Artist = artist,
            Album = album,
            TitleKey = NameKeys.Of(title)!,
            ArtistKey = NameKeys.Of(artist),
            CreatedAt = _time,
        };
    }

    private async Task ScanAsync(ScanScope? scope = null)
    {
        await using AsyncServiceScope serviceScope = _services.CreateAsyncScope();
        ILibraryScanner scanner = serviceScope.ServiceProvider.GetRequiredService<ILibraryScanner>();
        await scanner.ScanAsync(scope ?? ScanScope.Full, Guid.NewGuid());
    }

    private Task AudioAsync(string relativePath, string title, string artist, string? album)
    {
        return TestMediaGenerator.CreateAudioAsync(
            _media.Combine(relativePath),
            AudioFormat.Mp3,
            new TestTags { Title = title, Artist = artist, Album = album });
    }

    private static ServiceProvider CreateServices(string mediaPath, Action<IServiceCollection>? configure = null)
    {
        Dictionary<string, string?> settings = TestDatabaseSettings.ToConfiguration(DatabaseName);
        settings["MEDIA_PATH"] = mediaPath;
        settings["Metadata:FfprobePath"] = FfmpegTool.FfprobePath;
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();

        ServiceCollection services = new();
        services.AddSingleton(configuration);
        services.AddLogging();
        services.AddWaveMpData();
        services.AddWaveMpSettings();
        services.AddWaveMpMetadata();
        services.AddWaveMpJobs();
        services.AddWaveMpScanning();
        configure?.Invoke(services);
        return services.BuildServiceProvider();
    }
}
