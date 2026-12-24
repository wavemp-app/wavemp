using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using WaveMP.Core.Playlists.Covers;
using WaveMP.Core.Playlists.LibraryImports;
using WaveMP.Core.Playlists.Options;
using WaveMP.Core.Playlists.Playlists;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;
using WaveMP.Data.Repositories;
using WaveMP.Testing.Libraries;

namespace WaveMP.Core.Playlists.Tests.LibraryImports;

[TestFixture]
public class LibraryImportServiceTests
{
    private static readonly DateTimeOffset _now = new(2026, 12, 24, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _firstSeen = new(2026, 6, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _added = new(2014, 2, 3, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _played = new(2025, 8, 9, 20, 30, 0, TimeSpan.Zero);
    private readonly Guid _userId = Guid.CreateVersion7();
    private readonly LibrarySongRow _blood = Song("Blood in the Cut", "K.Flay", "Solutions", 215);
    private readonly LibrarySongRow _high = Song("High Enough", "K.Flay", "Solutions", 210);
    private readonly LibrarySongRow _ballad = Song("Ballad", "Beta Singer", "Live", 300);
    private IPlaylistRepository _playlists = null!;
    private IWantedTrackRepository _wantedTracks = null!;
    private IPlaylistService _playlistService = null!;
    private ILibraryImportRepository _libraryImports = null!;
    private PlaylistOptions _options = null!;
    private LibraryImportService _service = null!;
    private Dictionary<Guid, ImportedTrackStateRow> _states = null!;
    private List<string> _playlistNames = null!;

    [SetUp]
    public void SetUp()
    {
        _playlists = Substitute.For<IPlaylistRepository>();
        _wantedTracks = Substitute.For<IWantedTrackRepository>();
        _playlistService = Substitute.For<IPlaylistService>();
        _libraryImports = Substitute.For<ILibraryImportRepository>();
        _options = new PlaylistOptions();
        _playlistNames = [];
        _states = new[] { _blood, _high, _ballad }.ToDictionary(
            song => song.TrackId,
            song => new ImportedTrackStateRow(song.TrackId, _firstSeen, null, 0));
        _wantedTracks.ListLibrarySongsAsync(
                Arg.Any<IReadOnlyCollection<string>>(),
                Arg.Any<IReadOnlyCollection<string>>(),
                Arg.Any<CancellationToken>())
            .Returns([_blood, _high, _ballad]);
        _wantedTracks.ListByTitleKeysAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns([]);
        _wantedTracks.ListTrackFilesByNamesAsync(
                Arg.Any<IReadOnlyCollection<string>>(),
                Arg.Any<CancellationToken>())
            .Returns([new LibraryFileRow(_high.TrackId, "K.Flay/Solutions/02 High Enough.flac")]);
        _libraryImports.ListTrackStatesAsync(
                _userId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>())
            .Returns(call => [.. call.ArgAt<IReadOnlyCollection<Guid>>(1)
                .Where(_states.ContainsKey)
                .Select(id => _states[id])]);
        _libraryImports.ListPlaylistNamesAsync(_userId, Arg.Any<CancellationToken>()).Returns(_ => _playlistNames);
        _libraryImports.ApplyAsync(
                _userId,
                Arg.Any<IReadOnlyList<ImportedTrackValues>>(),
                Arg.Any<DateTimeOffset>(),
                Arg.Any<CancellationToken>())
            .Returns(new LibraryImportChange(1, 7, 1));
        _playlists.CreateImportedAsync(
                Arg.Any<IReadOnlyList<PlaylistImport>>(),
                Arg.Any<IReadOnlyList<WantedTrack>>(),
                Arg.Any<CancellationToken>())
            .Returns(PlaylistEntryChange.Of(PlaylistEntryChangeStatus.Done));
        _playlistService.GetAsync(_userId, Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call => new PlaylistItem(
                new PlaylistRow(call.ArgAt<Guid>(1), "Imported", 0, 0, null, _now, _now),
                PlaylistCover.None));
        TimeProvider timeProvider = Substitute.For<TimeProvider>();
        timeProvider.GetUtcNow().Returns(_now);
        _service = new LibraryImportService(
            _playlists,
            _wantedTracks,
            _playlistService,
            _libraryImports,
            timeProvider,
            Microsoft.Extensions.Options.Options.Create(_options),
            NullLogger<LibraryImportService>.Instance);
    }

    [Test]
    public async Task PreviewAsync_LibraryFile_MatchesByPathThenByTitleArtistAndDurationAndCountsWhatItTakesOver()
    {
        _states[_ballad.TrackId] = _states[_ballad.TrackId] with { Rating = 2 };
        _playlistNames.Add("ROAD TRIP");
        byte[] file = new AppleMusicLibraryFile()
            // Another album and a slightly different duration: title, artist and duration decide.
            .AddTrack(
                1,
                "Blood In The Cut",
                "K Flay",
                "Life as a Dog",
                216_000,
                rating: 100,
                playCount: 3,
                lastPlayed: _played,
                added: _added)
            // Found by the folder and name of its file, whatever its tags say.
            .AddTrack(
                2,
                "Track 02",
                "Unknown",
                milliseconds: 1_000,
                location: "file://localhost/C:/Users/me/Music/K.Flay/Solutions/02%20High%20Enough.flac",
                playCount: 4,
                lastPlayed: _played)
            .AddTrack(3, "Ballad", "Beta Singer", "Other", 300_000, rating: 60, added: _now.AddDays(-1))
            .AddTrack(4, "Zebra", "Nobody", "Nowhere", 200_000, rating: 40, playCount: 9)
            .AddTrack(5, "Alpha", "Nobody", milliseconds: 100_000)
            .AddTrack(6, "Ballad", "Beta Singer", "Live", 30_000)
            .AddTrack(7, "Episode 1", "A Host", kindKey: "Podcast")
            .AddPlaylist("Road Trip", 1, 2)
            .AddPlaylist("Mixed", 1, 4, 5, 7, 4)
            .ToBytes();

        LibraryImportSummary summary = await _service.PreviewAsync(new LibraryImportRequest(_userId, true, file));

        summary.Status.Should().Be(LibraryImportStatus.Ok);
        (summary.SongCount, summary.MatchedCount, summary.UnmatchedCount).Should().Be((6, 3, 3));
        // The library has no "Ballad" of 30 seconds: the duration must agree.
        summary.UnmatchedSongs.Select(song => song.Title).Should().Equal("Ballad", "Alpha", "Zebra");
        (summary.RatingCount, summary.NewRatingCount).Should().Be((2, 1));
        (summary.PlayedSongCount, summary.PlayCount).Should().Be((2, 7));
        summary.EarlierDateAddedCount.Should().Be(1);
        summary.MayChangeDatesAdded.Should().BeTrue();
        summary.Playlists
            .Select(playlist => (
                playlist.Name,
                playlist.Status,
                playlist.SongCount,
                playlist.InLibraryCount,
                playlist.WantedCount))
            .Should().Equal(
                ("Road Trip", LibraryImportPlaylistStatus.Exists, 2, 2, 0),
                ("Mixed", LibraryImportPlaylistStatus.New, 5, 1, 4));
        await _libraryImports.DidNotReceiveWithAnyArgs().ApplyAsync(default, default!, default, default);
        await _playlists.DidNotReceiveWithAnyArgs().CreateImportedAsync(default!, default!, default);
    }

    [Test]
    public async Task ImportAsync_AllParts_TakesOverTheValuesOfEachSongOnceAndCreatesTheNewPlaylists()
    {
        IReadOnlyList<ImportedTrackValues> values = [];
        _libraryImports.ApplyAsync(
                _userId,
                Arg.Do<IReadOnlyList<ImportedTrackValues>>(applied => values = applied),
                _now,
                Arg.Any<CancellationToken>())
            .Returns(new LibraryImportChange(1, 12, 1));
        IReadOnlyList<PlaylistImport> imports = [];
        IReadOnlyList<WantedTrack> wanted = [];
        _playlists.CreateImportedAsync(
                Arg.Do<IReadOnlyList<PlaylistImport>>(created => imports = created),
                Arg.Do<IReadOnlyList<WantedTrack>>(created => wanted = created),
                Arg.Any<CancellationToken>())
            .Returns(PlaylistEntryChange.Of(PlaylistEntryChangeStatus.Done));
        DateTimeOffset later = _played.AddDays(10);
        byte[] file = new AppleMusicLibraryFile()
            // The same song twice in the other library: the best rating, all plays, the last play, the first date.
            .AddTrack(
                1,
                "Blood in the Cut",
                "K.Flay",
                milliseconds: 215_000,
                rating: 40,
                playCount: 5,
                lastPlayed: _played,
                added: _added)
            .AddTrack(
                2,
                "Blood in the Cut",
                "K.Flay",
                milliseconds: 215_500,
                rating: 80,
                playCount: 7,
                lastPlayed: later,
                added: _added.AddYears(1))
            .AddTrack(3, "Missing Song", "Nobody", "Nowhere", 200_000)
            .AddPlaylist("Favorites", 2, 3)
            .ToBytes();

        LibraryImportSummary summary = await _service.ImportAsync(
            new LibraryImportRequest(_userId, true, file),
            LibraryImportParts.All);

        values.Should().BeEquivalentTo([new ImportedTrackValues(_blood.TrackId, 4, 12, later, _added)]);
        PlaylistImport import = imports.Should().ContainSingle().Subject;
        import.Playlist.Name.Should().Be("Favorites");
        import.Playlist.UserId.Should().Be(_userId);
        WantedTrack missing = wanted.Should().ContainSingle().Subject;
        (missing.Title, missing.Artist, missing.Album).Should().Be(("Missing Song", "Nobody", "Nowhere"));
        import.Entries.Should().Equal(
            new PlaylistImportEntry(_blood.TrackId, null),
            new PlaylistImportEntry(null, missing.Id));
        (summary.NewRatingCount, summary.PlayCount, summary.EarlierDateAddedCount).Should().Be((1, 12, 1));
        LibraryImportPlaylist playlist = summary.Playlists.Should().ContainSingle().Subject;
        playlist.Status.Should().Be(LibraryImportPlaylistStatus.Imported);
        playlist.PlaylistId.Should().Be(import.Playlist.Id);
        (playlist.InLibraryCount, playlist.WantedCount).Should().Be((1, 1));
    }

    [Test]
    public async Task ImportAsync_ProfileThatIsNoAdmin_LeavesTheDatesAddedAsTheyAre()
    {
        IReadOnlyList<ImportedTrackValues> values = [];
        _libraryImports.ApplyAsync(
                _userId,
                Arg.Do<IReadOnlyList<ImportedTrackValues>>(applied => values = applied),
                _now,
                Arg.Any<CancellationToken>())
            .Returns(new LibraryImportChange(1, 0, 0));
        byte[] file = new AppleMusicLibraryFile()
            .AddTrack(1, "Blood in the Cut", "K.Flay", milliseconds: 215_000, rating: 20, added: _added)
            .ToBytes();

        LibraryImportSummary summary = await _service.ImportAsync(
            new LibraryImportRequest(_userId, false, file),
            LibraryImportParts.All);

        values.Should().BeEquivalentTo([new ImportedTrackValues(_blood.TrackId, 1, 0, _added, null)]);
        summary.MayChangeDatesAdded.Should().BeFalse();
        summary.EarlierDateAddedCount.Should().Be(0);
    }

    [Test]
    public async Task ImportAsync_OnlyThePlaylists_StoresNoValues()
    {
        byte[] file = new AppleMusicLibraryFile()
            .AddTrack(1, "Blood in the Cut", "K.Flay", milliseconds: 215_000, rating: 20, playCount: 3)
            .AddPlaylist("One", 1)
            .ToBytes();

        LibraryImportSummary summary = await _service.ImportAsync(
            new LibraryImportRequest(_userId, true, file),
            new LibraryImportParts(true, false, false, false));

        await _libraryImports.DidNotReceiveWithAnyArgs().ApplyAsync(default, default!, default, default);
        (summary.NewRatingCount, summary.PlayedSongCount, summary.PlayCount, summary.EarlierDateAddedCount)
            .Should().Be((0, 0, 0, 0));
        summary.Playlists.Single().Status.Should().Be(LibraryImportPlaylistStatus.Imported);
    }

    [Test]
    public async Task ImportAsync_WithoutThePlaylists_MarksThemAsSkippedAndCreatesNone()
    {
        byte[] file = new AppleMusicLibraryFile()
            .AddTrack(1, "Blood in the Cut", "K.Flay", milliseconds: 215_000, playCount: 3, lastPlayed: _played)
            .AddPlaylist("One", 1)
            .ToBytes();

        LibraryImportSummary summary = await _service.ImportAsync(
            new LibraryImportRequest(_userId, true, file),
            new LibraryImportParts(false, true, true, true));

        summary.Playlists.Single().Status.Should().Be(LibraryImportPlaylistStatus.Skipped);
        await _playlists.DidNotReceiveWithAnyArgs().CreateImportedAsync(default!, default!, default);
        await _libraryImports.Received(1).ApplyAsync(
            _userId,
            Arg.Any<IReadOnlyList<ImportedTrackValues>>(),
            _now,
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task ImportAsync_SongRemovedWhileThePlaylistsAreStored_FindsTheSongsAgain()
    {
        _playlists.CreateImportedAsync(
                Arg.Any<IReadOnlyList<PlaylistImport>>(),
                Arg.Any<IReadOnlyList<WantedTrack>>(),
                Arg.Any<CancellationToken>())
            .Returns(
                PlaylistEntryChange.Of(PlaylistEntryChangeStatus.TrackNotFound),
                PlaylistEntryChange.Of(PlaylistEntryChangeStatus.Done));
        byte[] file = new AppleMusicLibraryFile()
            .AddTrack(1, "Blood in the Cut", "K.Flay", milliseconds: 215_000)
            .AddPlaylist("One", 1)
            .ToBytes();

        LibraryImportSummary summary = await _service.ImportAsync(
            new LibraryImportRequest(_userId, true, file),
            LibraryImportParts.All);

        summary.Playlists.Single().Status.Should().Be(LibraryImportPlaylistStatus.Imported);
        await _playlists.ReceivedWithAnyArgs(2).CreateImportedAsync(default!, default!, default);
    }

    [Test]
    public async Task PreviewAsync_PlaylistsBeyondTheLimits_AreLeftOut()
    {
        _options.MaxEntries = 2;
        _options.MaxImportPlaylists = 2;
        byte[] file = new AppleMusicLibraryFile()
            .AddTrack(1, "Blood in the Cut", "K.Flay", milliseconds: 215_000)
            .AddPlaylist("Too long", 1, 1, 1)
            .AddPlaylist("First", 1)
            .AddPlaylist("Second", 1, 1)
            .AddPlaylist("Third", 1)
            .ToBytes();

        LibraryImportSummary summary = await _service.PreviewAsync(new LibraryImportRequest(_userId, true, file));

        summary.Playlists.Select(playlist => playlist.Status).Should().Equal(
            LibraryImportPlaylistStatus.TooLarge,
            LibraryImportPlaylistStatus.New,
            LibraryImportPlaylistStatus.New,
            LibraryImportPlaylistStatus.TooLarge);
    }

    [Test]
    public async Task PreviewAsync_ManySongsOrPlays_IsTooLarge()
    {
        _options.MaxLibraryImportSongs = 1;
        byte[] twoSongs = new AppleMusicLibraryFile().AddTrack(1, "A", "X").AddTrack(2, "B", "X").ToBytes();
        (await _service.PreviewAsync(new LibraryImportRequest(_userId, true, twoSongs)))
            .Status.Should().Be(LibraryImportStatus.TooLarge);

        _options.MaxLibraryImportSongs = 10;
        _options.MaxLibraryImportPlays = 5;
        byte[] plays = new AppleMusicLibraryFile()
            .AddTrack(1, "Blood in the Cut", "K.Flay", milliseconds: 215_000, playCount: 6)
            .ToBytes();
        (await _service.PreviewAsync(new LibraryImportRequest(_userId, true, plays)))
            .Status.Should().Be(LibraryImportStatus.TooLarge);
        (await _service.ImportAsync(new LibraryImportRequest(_userId, true, plays), LibraryImportParts.All))
            .Status.Should().Be(LibraryImportStatus.TooLarge);
        await _libraryImports.DidNotReceiveWithAnyArgs().ApplyAsync(default, default!, default, default);
    }

    [Test]
    public async Task PreviewAsync_NoLibraryFile_IsUnrecognizedOrEmpty()
    {
        (await _service.PreviewAsync(new LibraryImportRequest(_userId, true, "#EXTM3U\na.mp3\n"u8.ToArray())))
            .Status.Should().Be(LibraryImportStatus.Unrecognized);
        (await _service.PreviewAsync(new LibraryImportRequest(_userId, true, new AppleMusicLibraryFile().ToBytes())))
            .Status.Should().Be(LibraryImportStatus.Empty);
        await _wantedTracks.DidNotReceiveWithAnyArgs().ListLibrarySongsAsync(default!, default!, default);
    }

    private static LibrarySongRow Song(string title, string artist, string album, int seconds)
    {
        return new LibrarySongRow(Guid.CreateVersion7(), title, [artist], album, TimeSpan.FromSeconds(seconds), true);
    }
}
