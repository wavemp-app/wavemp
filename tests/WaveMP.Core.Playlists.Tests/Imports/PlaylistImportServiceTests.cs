using System.Text;
using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using WaveMP.Core.Playlists.Covers;
using WaveMP.Core.Playlists.Imports;
using WaveMP.Core.Playlists.Options;
using WaveMP.Core.Playlists.Playlists;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Playlists.Tests.Imports;

[TestFixture]
public class PlaylistImportServiceTests
{
    private static readonly DateTimeOffset _now = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);
    private readonly Guid _userId = Guid.CreateVersion7();
    private readonly LibrarySongRow _blood = Song("Blood in the Cut", "K.Flay", "Solutions", 215);
    private readonly LibrarySongRow _highEnough = Song("High Enough", "K.Flay", "Solutions", 210);
    private readonly LibrarySongRow _liveVersion = Song("Ballad (Live)", "Beta Singer", "Live", 300);
    private IPlaylistRepository _playlists = null!;
    private IWantedTrackRepository _wantedTracks = null!;
    private IPlaylistService _playlistService = null!;
    private PlaylistOptions _options = null!;
    private PlaylistImportService _service = null!;
    private List<WantedTrackRow> _existingWanted = null!;

    [SetUp]
    public void SetUp()
    {
        _playlists = Substitute.For<IPlaylistRepository>();
        _wantedTracks = Substitute.For<IWantedTrackRepository>();
        _playlistService = Substitute.For<IPlaylistService>();
        _options = new PlaylistOptions();
        _existingWanted = [];
        _wantedTracks.ListLibrarySongsAsync(
                Arg.Any<IReadOnlyCollection<string>>(),
                Arg.Any<IReadOnlyCollection<string>>(),
                Arg.Any<CancellationToken>())
            .Returns([_blood, _highEnough, _liveVersion]);
        _wantedTracks.ListByTitleKeysAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns(_ => _existingWanted);
        _wantedTracks.ListTrackFilesByNamesAsync(
                Arg.Any<IReadOnlyCollection<string>>(),
                Arg.Any<CancellationToken>())
            .Returns([]);
        _playlists.CreateImportedAsync(
                Arg.Any<IReadOnlyList<PlaylistImport>>(),
                Arg.Any<IReadOnlyList<WantedTrack>>(),
                Arg.Any<CancellationToken>())
            .Returns(PlaylistEntryChange.Of(PlaylistEntryChangeStatus.Done));
        _playlists.ListLinkedAsync(
                Arg.Any<Guid>(),
                Arg.Any<PlaylistSource>(),
                Arg.Any<IReadOnlyCollection<string>>(),
                Arg.Any<CancellationToken>())
            .Returns([]);
        _playlistService.GetAsync(_userId, Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call => new PlaylistItem(
                new PlaylistRow(call.ArgAt<Guid>(1), "Imported", 0, 0, null, _now, _now),
                PlaylistCover.None));
        TimeProvider timeProvider = Substitute.For<TimeProvider>();
        timeProvider.GetUtcNow().Returns(_now);
        _service = new PlaylistImportService(
            _playlists,
            _wantedTracks,
            _playlistService,
            timeProvider,
            Microsoft.Extensions.Options.Options.Create(_options),
            NullLogger<PlaylistImportService>.Instance);
    }

    [Test]
    public async Task PreviewAsync_File_TellsForEverySongWhetherTheLibraryHasIt()
    {
        WantedTrackRow wanted = new(Guid.CreateVersion7(), "Already Wanted", "K.Flay", null, null, _now, null);
        _existingWanted.Add(wanted);
        const string Text = """
            #EXTM3U
            #EXTINF:216,K Flay - Blood In The Cut
            a.mp3
            #EXTINF:300,Beta Singer - Ballad
            b.mp3
            #EXTINF:200,k.flay - already wanted
            c.mp3
            #EXTINF:200,Nobody - Nowhere
            d.mp3
            #EXTINF:200,Nobody - Nowhere
            e.mp3
            """;

        PlaylistImportPreview preview = await _service.PreviewAsync(Encoding.UTF8.GetBytes(Text), "mix.m3u");

        preview.Status.Should().Be(PlaylistFileStatus.Ok);
        IReadOnlyList<SongResolution> songs = preview.Playlists.Single().Songs;
        songs.Select(song => song.Status).Should().Equal(
            SongImportStatus.InLibrary,
            SongImportStatus.Missing,
            SongImportStatus.Wanted,
            SongImportStatus.Missing,
            SongImportStatus.Missing);
        songs[0].TrackId.Should().Be(_blood.TrackId);
        songs[1].PossibleTrackIds.Select(possible => possible.TrackId).Should().Equal(_liveVersion.TrackId);
        songs[2].WantedTrackId.Should().Be(wanted.Id);
        songs[3].WantedTrackId.Should().Be(songs[4].WantedTrackId);
        songs[3].PossibleTrackIds.Should().BeEmpty();
        PreviewedPlaylist playlist = preview.Playlists.Single();
        playlist.InLibraryCount.Should().Be(1);
        playlist.WantedCount.Should().Be(4);
        playlist.PossibleMatchCount.Should().Be(1);
    }

    [Test]
    public async Task PreviewAsync_PathOfAFileOfTheLibrary_FindsTheSongByItsFile()
    {
        _wantedTracks.ListTrackFilesByNamesAsync(
                Arg.Is<IReadOnlyCollection<string>>(names => names.Contains("01 - other name.mp3")),
                Arg.Any<CancellationToken>())
            .Returns([new LibraryFileRow(_highEnough.TrackId, "K.Flay/Solutions/01 - Other Name.mp3")]);

        PlaylistImportPreview preview = await _service.PreviewAsync(
            Encoding.UTF8.GetBytes("/mnt/music/K.Flay/Solutions/01 - Other Name.mp3\n"),
            "files.m3u");

        SongResolution song = preview.Playlists.Single().Songs.Single();
        song.Status.Should().Be(SongImportStatus.InLibrary);
        song.TrackId.Should().Be(_highEnough.TrackId);
    }

    [Test]
    public async Task FindLibraryTracksAsync_Songs_NamesTheTrackOfEachSongByPathOrTagsInTheirOrder()
    {
        _wantedTracks.ListTrackFilesByNamesAsync(
                Arg.Is<IReadOnlyCollection<string>>(names => names.Contains("01 - other name.mp3")),
                Arg.Any<CancellationToken>())
            .Returns([new LibraryFileRow(_highEnough.TrackId, "K.Flay/Solutions/01 - Other Name.mp3")]);

        IReadOnlyList<Guid?> tracks = await _service.FindLibraryTracksAsync([
            new ImportedSong("Blood in the Cut", ["K.Flay"], "Solutions", TimeSpan.FromSeconds(215)),
            new ImportedSong("  ", ["Nobody"]),
            new ImportedSong("Unknown", ["Nobody"], null, null, "/data/music/Nobody/Unknown.mp3"),
            new ImportedSong("Wrong Tags", ["Someone"], null, null, "/srv/K.Flay/Solutions/01 - Other Name.mp3"),
        ]);

        tracks.Should().Equal(_blood.TrackId, null, null, _highEnough.TrackId);
    }

    [Test]
    public async Task FindLibraryTracksAsync_NoUsableSong_ReadsNothing()
    {
        IReadOnlyList<Guid?> tracks = await _service.FindLibraryTracksAsync([new ImportedSong("", [])]);

        tracks.Should().Equal((Guid?)null);
        await _wantedTracks.DidNotReceiveWithAnyArgs().ListLibrarySongsAsync(default!, default!, default);
    }

    [Test]
    public async Task PreviewAsync_DamagedFile_ReturnsItsStatusAndReadsNothingElse()
    {
        PlaylistImportPreview preview = await _service.PreviewAsync([0x00, 0x01, 0x02], "x.bin");

        preview.Status.Should().Be(PlaylistFileStatus.Unrecognized);
        await _wantedTracks.DidNotReceiveWithAnyArgs().ListLibrarySongsAsync(default!, default!, default);
    }

    [Test]
    public async Task ImportAsync_SongsWithAndWithoutFile_CreatesThePlaylistsWithWantedSongsAtTheirPositions()
    {
        IReadOnlyList<PlaylistImport> imports = [];
        IReadOnlyList<WantedTrack> created = [];
        _playlists.CreateImportedAsync(
                Arg.Do<IReadOnlyList<PlaylistImport>>(value => imports = value),
                Arg.Do<IReadOnlyList<WantedTrack>>(value => created = value),
                Arg.Any<CancellationToken>())
            .Returns(PlaylistEntryChange.Of(PlaylistEntryChangeStatus.Done));
        ImportedSong missing = new("  Nowhere  ", ["Nobody", " "], "Somewhere", TimeSpan.FromSeconds(200));

        PlaylistImportResult result = await _service.ImportAsync(
            _userId,
            [
                new ImportedPlaylist(
                    " Road  Trip ",
                    [missing, new ImportedSong("Blood in the Cut", ["K.Flay"]), missing]),
                new ImportedPlaylist("Live", [new ImportedSong("Ballad", ["Beta Singer"])]),
            ]);

        result.Status.Should().Be(PlaylistImportStatus.Ok);
        result.Playlists.Select(item => (item.InLibrary, item.Wanted)).Should().Equal((1, 2), (0, 1));
        imports.Select(import => import.Playlist.Name).Should().Equal("Road Trip", "Live");
        imports.Should().OnlyContain(import => import.Playlist.UserId == _userId);
        WantedTrack nowhere = created.Single(track => track.Title == "Nowhere");
        nowhere.Should().BeEquivalentTo(new
        {
            Artist = "Nobody",
            Album = "Somewhere",
            Duration = TimeSpan.FromSeconds(200),
            TitleKey = "nowhere",
            ArtistKey = "nobody",
            CreatedAt = _now,
        });
        created.Should().HaveCount(2);
        imports[0].Entries.Should().Equal(
            new PlaylistImportEntry(null, nowhere.Id),
            new PlaylistImportEntry(_blood.TrackId, null),
            new PlaylistImportEntry(null, nowhere.Id));
        Guid ballad = created.Single(track => track.Title == "Ballad").Id;
        await _wantedTracks.Received(1).AddMatchesAsync(
            Arg.Is<IReadOnlyList<WantedTrackMatchRow>>(matches =>
                matches.Count == 1 && matches[0].WantedTrackId == ballad && matches[0].TrackId == _liveVersion.TrackId),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task ImportAsync_SongRemovedWhileStoring_TriesAgainWithTheLibraryOfNow()
    {
        _playlists.CreateImportedAsync(
                Arg.Any<IReadOnlyList<PlaylistImport>>(),
                Arg.Any<IReadOnlyList<WantedTrack>>(),
                Arg.Any<CancellationToken>())
            .Returns(
                PlaylistEntryChange.Of(PlaylistEntryChangeStatus.TrackNotFound),
                PlaylistEntryChange.Of(PlaylistEntryChangeStatus.Done));

        PlaylistImportResult result = await _service.ImportAsync(
            _userId,
            [new ImportedPlaylist("Retry", [new ImportedSong("Blood in the Cut", ["K.Flay"])])]);

        result.Status.Should().Be(PlaylistImportStatus.Ok);
        await _playlists.ReceivedWithAnyArgs(2).CreateImportedAsync(default!, default!, default);
    }

    [Test]
    public async Task ImportAsync_InvalidImports_CreateNothing()
    {
        _options.MaxEntries = 2;
        ImportedSong song = new("Song", ["Artist"]);

        (await _service.ImportAsync(_userId, [])).Status.Should().Be(PlaylistImportStatus.Empty);
        (await _service.ImportAsync(_userId, [new ImportedPlaylist("Empty", [])])).Status
            .Should().Be(PlaylistImportStatus.Empty);
        (await _service.ImportAsync(_userId, [new ImportedPlaylist("   ", [song])])).Status
            .Should().Be(PlaylistImportStatus.InvalidName);
        (await _service.ImportAsync(_userId, [new ImportedPlaylist("Untitled", [new ImportedSong("  ", [])])]))
            .Status.Should().Be(PlaylistImportStatus.InvalidSong);
        PlaylistImportResult full = await _service.ImportAsync(
            _userId,
            [new ImportedPlaylist("Full", [song, song, song])]);
        full.Status.Should().Be(PlaylistImportStatus.Full);
        full.Max.Should().Be(2);

        await _playlists.DidNotReceiveWithAnyArgs().CreateImportedAsync(default!, default!, default);
    }

    [Test]
    public async Task PreviewAsync_PlaylistOfAServiceImportedBefore_NamesThePlaylistItUpdatesUnderItsNameOfNow()
    {
        LinkedPlaylistRow existing = new(Guid.CreateVersion7(), "My Road Trip", PlaylistSource.Spotify, "list1");
        _playlists.ListLinkedAsync(
                _userId,
                PlaylistSource.Spotify,
                Arg.Is<IReadOnlyCollection<string>>(ids => ids.SequenceEqual(new[] { "list1", "list2" })),
                Arg.Any<CancellationToken>())
            .Returns([existing]);

        PlaylistImportPreview preview = await _service.PreviewAsync(
            _userId,
            PlaylistFileFormat.Spotify,
            [
                new ImportedPlaylist(
                    "Road Trip",
                    [new ImportedSong("Blood in the Cut", ["K.Flay"], Isrc: "us-ab1-26-00001")],
                    new ImportedPlaylistSource(PlaylistSource.Spotify, "list1")),
                new ImportedPlaylist(
                    "New",
                    [new ImportedSong("Nowhere", ["Nobody"], Isrc: "no code")],
                    new ImportedPlaylistSource(PlaylistSource.Spotify, "list2")),
            ]);

        preview.Format.Should().Be(PlaylistFileFormat.Spotify);
        preview.Playlists.Select(playlist => (playlist.Playlist.Name, playlist.Existing)).Should().Equal(
            ("My Road Trip", existing),
            ("New", null));
        preview.Playlists.Select(playlist => playlist.Playlist.Songs.Single().Isrc)
            .Should().Equal("USAB12600001", null);
        preview.Playlists[0].Songs.Single().TrackId.Should().Be(_blood.TrackId);
    }

    [Test]
    public async Task ImportAsync_PlaylistOfAServiceImportedBefore_UpdatesItAndCreatesTheOthers()
    {
        IReadOnlyList<PlaylistImport> imports = [];
        _playlists.CreateImportedAsync(
                Arg.Do<IReadOnlyList<PlaylistImport>>(value => imports = value),
                Arg.Any<IReadOnlyList<WantedTrack>>(),
                Arg.Any<CancellationToken>())
            .Returns(PlaylistEntryChange.Of(PlaylistEntryChangeStatus.Done));
        LinkedPlaylistRow existing = new(Guid.CreateVersion7(), "Old Name", PlaylistSource.AppleMusic, "p.1");
        _playlists.ListLinkedAsync(
                _userId,
                PlaylistSource.AppleMusic,
                Arg.Any<IReadOnlyCollection<string>>(),
                Arg.Any<CancellationToken>())
            .Returns([existing]);
        ImportedSong song = new("Blood in the Cut", ["K.Flay"]);

        PlaylistImportResult result = await _service.ImportAsync(
            _userId,
            [
                new ImportedPlaylist("New Name", [song], new ImportedPlaylistSource(PlaylistSource.AppleMusic, "p.1")),
                new ImportedPlaylist("Other", [song], new ImportedPlaylistSource(PlaylistSource.AppleMusic, "p.2")),
                new ImportedPlaylist("File", [song]),
            ]);

        result.Status.Should().Be(PlaylistImportStatus.Ok);
        result.Playlists.Select(item => item.Updated).Should().Equal(true, false, false);
        imports.Select(import => (
                import.Replaces,
                import.Playlist.Name,
                import.Playlist.Source,
                import.Playlist.SourceId))
            .Should().Equal(
                (true, "New Name", PlaylistSource.AppleMusic, "p.1"),
                (false, "Other", PlaylistSource.AppleMusic, "p.2"),
                (false, "File", null, null));
        imports[0].Playlist.Id.Should().Be(existing.Id);
        imports[1].Playlist.Id.Should().NotBe(existing.Id);
    }

    [Test]
    public async Task ImportAsync_PlaylistToUpdateRemovedWhileStoring_TriesAgainAndCreatesIt()
    {
        _playlists.CreateImportedAsync(
                Arg.Any<IReadOnlyList<PlaylistImport>>(),
                Arg.Any<IReadOnlyList<WantedTrack>>(),
                Arg.Any<CancellationToken>())
            .Returns(
                PlaylistEntryChange.Of(PlaylistEntryChangeStatus.PlaylistNotFound),
                PlaylistEntryChange.Of(PlaylistEntryChangeStatus.Done));
        LinkedPlaylistRow existing = new(Guid.CreateVersion7(), "Gone", PlaylistSource.Spotify, "list1");
        _playlists.ListLinkedAsync(
                _userId,
                PlaylistSource.Spotify,
                Arg.Any<IReadOnlyCollection<string>>(),
                Arg.Any<CancellationToken>())
            .Returns([existing], new List<LinkedPlaylistRow>());

        PlaylistImportResult result = await _service.ImportAsync(
            _userId,
            [new ImportedPlaylist(
                "Again",
                [new ImportedSong("Blood in the Cut", ["K.Flay"])],
                new ImportedPlaylistSource(PlaylistSource.Spotify, "list1"))]);

        result.Status.Should().Be(PlaylistImportStatus.Ok);
        result.Playlists.Single().Updated.Should().BeFalse();
        await _playlists.Received(2).CreateImportedAsync(
            Arg.Any<IReadOnlyList<PlaylistImport>>(),
            Arg.Any<IReadOnlyList<WantedTrack>>(),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task ImportAsync_InvalidOrRepeatedSource_IsRefused()
    {
        ImportedSong song = new("Song", ["Artist"]);
        ImportedPlaylistSource source = new(PlaylistSource.Spotify, "list1");

        PlaylistImportResult twice = await _service.ImportAsync(
            _userId,
            [new ImportedPlaylist("A", [song], source), new ImportedPlaylist("B", [song], source)]);
        PlaylistImportResult blank = await _service.ImportAsync(
            _userId,
            [new ImportedPlaylist("A", [song], new ImportedPlaylistSource(PlaylistSource.Spotify, " list1"))]);
        PlaylistImportResult tooLong = await _service.ImportAsync(
            _userId,
            [
                new ImportedPlaylist(
                    "A",
                    [song],
                    new ImportedPlaylistSource(PlaylistSource.Spotify, new string('a', 256))),
            ]);

        twice.Status.Should().Be(PlaylistImportStatus.InvalidSource);
        blank.Status.Should().Be(PlaylistImportStatus.InvalidSource);
        tooLong.Status.Should().Be(PlaylistImportStatus.InvalidSource);
        await _playlists.DidNotReceiveWithAnyArgs().CreateImportedAsync(default!, default!, default);
    }

    private static LibrarySongRow Song(string title, string artist, string album, int seconds)
    {
        return new LibrarySongRow(
            Guid.CreateVersion7(),
            title,
            [artist],
            album,
            TimeSpan.FromSeconds(seconds),
            true);
    }
}
