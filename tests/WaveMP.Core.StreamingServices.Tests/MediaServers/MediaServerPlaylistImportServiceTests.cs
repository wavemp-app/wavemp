using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using WaveMP.Core.Playlists.Imports;
using WaveMP.Core.Playlists.Options;
using WaveMP.Core.StreamingServices.MediaServers;
using WaveMP.Core.StreamingServices.PlaylistImports;
using WaveMP.Core.StreamingServices.Results;
using WaveMP.Core.StreamingServices.Tests.Fakes;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.StreamingServices.Tests.MediaServers;

/// <summary>
/// The import of the playlists of media servers against the fakes of their APIs; the preview of the import and the
/// library are substitutes.
/// </summary>
[TestFixture]
public class MediaServerPlaylistImportServiceTests
{
    private readonly Guid _profile = Guid.NewGuid();
    private readonly Dictionary<string, Guid> _library = new(StringComparer.Ordinal);
    private readonly Dictionary<Guid, ImportedTrackStateRow> _states = [];
    private MediaServerHarness _harness = null!;
    private IPlaylistImportService _imports = null!;
    private ILibraryImportRepository _libraryImports = null!;
    private PlaylistOptions _options = null!;
    private IReadOnlyList<ImportedPlaylist> _previewed = [];
    private PlaylistFileFormat? _format;
    private IReadOnlyList<ImportedTrackValues>? _applied;

    [SetUp]
    public void SetUp()
    {
        _harness = new MediaServerHarness();
        _library.Clear();
        _states.Clear();
        _previewed = [];
        _format = null;
        _applied = null;
        _options = new PlaylistOptions();
        _imports = Substitute.For<IPlaylistImportService>();
        _imports.PreviewAsync(
                _profile,
                Arg.Any<PlaylistFileFormat>(),
                Arg.Any<IReadOnlyList<ImportedPlaylist>>(),
                Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                _format = call.ArgAt<PlaylistFileFormat>(1);
                _previewed = call.ArgAt<IReadOnlyList<ImportedPlaylist>>(2);
                return new PlaylistImportPreview(PlaylistFileStatus.Ok, _format, []);
            });
        _imports.ListLinkedAsync(
                Arg.Any<Guid>(),
                Arg.Any<PlaylistSource>(),
                Arg.Any<IReadOnlyCollection<string>>(),
                Arg.Any<CancellationToken>())
            .Returns([]);
        _imports.FindLibraryTracksAsync(Arg.Any<IReadOnlyList<ImportedSong>>(), Arg.Any<CancellationToken>())
            .Returns(call => [.. call.ArgAt<IReadOnlyList<ImportedSong>>(0).Select(LibraryTrackOf)]);
        _libraryImports = Substitute.For<ILibraryImportRepository>();
        _libraryImports.ListTrackStatesAsync(
                _profile,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>())
            .Returns(call => [.. call.ArgAt<IReadOnlyCollection<Guid>>(1).Select(StateOf)]);
        _libraryImports.ApplyAsync(
                _profile,
                Arg.Any<IReadOnlyList<ImportedTrackValues>>(),
                Arg.Any<DateTimeOffset>(),
                Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                _applied = call.ArgAt<IReadOnlyList<ImportedTrackValues>>(1);
                return new LibraryImportChange(
                    _applied.Count(value => value.Rating is not null),
                    _applied.Sum(value => value.PlayCount ?? 0),
                    0);
            });
    }

    [TearDown]
    public void TearDown()
    {
        _harness.Dispose();
    }

    [TestCase(MediaServerKind.Plex)]
    [TestCase(MediaServerKind.Jellyfin)]
    [TestCase(MediaServerKind.Emby)]
    [TestCase(MediaServerKind.Subsonic)]
    public async Task ListAsync_Pages_NameThePlaylistsWithTheirImportsAndTheNextOffset(MediaServerKind kind)
    {
        await _harness.ConnectAsync(_profile, kind);
        Testing.Http.FakeMediaServer server = _harness.ServerOf(kind);
        server.AddPlaylist("11", "Road Trip", "1", "2");
        server.AddPlaylist("12", "Calm");
        server.AddPlaylist("13", "Party", "3");
        string key = KeyOf(kind);
        LinkedPlaylistRow imported = new(Guid.CreateVersion7(), "Road Trip (mine)", SourceOf(kind), key + ":11");
        _imports.ListLinkedAsync(
                _profile,
                SourceOf(kind),
                Arg.Is<IReadOnlyCollection<string>>(ids => ids.Contains(key + ":11")),
                Arg.Any<CancellationToken>())
            .Returns([imported]);

        StreamingResult<ServicePlaylistPage> first = await Service().ListAsync(_profile, kind, 0, 2);
        StreamingResult<ServicePlaylistPage> second = await Service().ListAsync(
            _profile,
            kind,
            first.Value!.NextOffset!.Value,
            2);

        first.Value.Items.Select(item => (item.Id, item.Kind, item.Name, item.SongCount, item.CanImport))
            .Should().Equal(
                ("11", ServicePlaylistKind.Playlist, "Road Trip", 2, true),
                ("12", ServicePlaylistKind.Playlist, "Calm", 0, true));
        first.Value.Items[0].Imported.Should().Be(imported);
        first.Value.Items[0].ImageUrl.Should().BeNull();
        first.Value.NextOffset.Should().Be(2);
        second.Value!.Items.Select(item => item.Id).Should().Equal("13");
        second.Value.NextOffset.Should().BeNull();
    }

    [Test]
    public async Task ListAsync_Plex_LeavesVideoPlaylistsOut()
    {
        await _harness.ConnectAsync(_profile, MediaServerKind.Plex);
        _harness.Plex.AddPlaylist("1", "Songs");
        _harness.Plex.VideoPlaylists.Add(new Testing.Http.FakeMediaPlaylist("2", "Films", []));

        StreamingResult<ServicePlaylistPage> page = await Service().ListAsync(_profile, MediaServerKind.Plex, 0, 50);

        page.Value!.Items.Select(item => item.Name).Should().Equal("Songs");
        _harness.Plex.Requests.Should().Contain(request => request.Contains("playlistType=audio"));
    }

    [Test]
    public async Task ListAsync_NotConnected_IsNotConnected()
    {
        StreamingResult<ServicePlaylistPage> page = await Service().ListAsync(_profile, MediaServerKind.Plex, 0, 50);

        page.Status.Should().Be(StreamingStatus.NotConnected);
        _harness.Web.Requests.Should().BeEmpty();
    }

    [Test]
    public async Task ListAsync_TokenRevoked_MarksTheConnectionAsFailed()
    {
        await _harness.ConnectAsync(_profile, MediaServerKind.Plex);
        _harness.Plex.Token = "revoked";

        StreamingResult<ServicePlaylistPage> page = await Service().ListAsync(_profile, MediaServerKind.Plex, 0, 50);
        StreamingResult<ServicePlaylistPage> again = await Service().ListAsync(_profile, MediaServerKind.Plex, 0, 50);

        page.Status.Should().Be(StreamingStatus.AuthorizationFailed);
        again.Status.Should().Be(StreamingStatus.AuthorizationFailed);
        _harness.Connections.Stored.Single().Status.Should().Be(StreamingConnectionStatus.AuthorizationFailed);
    }

    [TestCase(MediaServerKind.Plex, "/music/ABBA/Arrival/Dancing Queen.flac")]
    [TestCase(MediaServerKind.Jellyfin, "/music/ABBA/Arrival/Dancing Queen.flac")]
    [TestCase(MediaServerKind.Emby, "/music/ABBA/Arrival/Dancing Queen.flac")]
    [TestCase(MediaServerKind.Subsonic, "music/ABBA/Arrival/Dancing Queen.flac")]
    public async Task PreviewAsync_Playlist_PassesTheSongsWithTheirPathsAndTheSourceOn(
        MediaServerKind kind,
        string path)
    {
        await _harness.ConnectAsync(_profile, kind);
        Testing.Http.FakeMediaServer server = _harness.ServerOf(kind);
        server.AddSong("1", "Dancing Queen", "ABBA", "Arrival", 231);
        server.AddSong("2", "A Clip", "ABBA", isVideo: true);
        server.AddSong("3", "Get Lucky", "Daft Punk", "Random Access Memories", 369);
        server.AddPlaylist("21", "Road Trip", "1", "2", "3", "missing");

        StreamingResult<MediaServerImportPreview> result = await Service().PreviewAsync(_profile, kind, ["21"]);

        result.Status.Should().Be(StreamingStatus.Done);
        _format.Should().Be(MediaServerKinds.FormatOf(kind));
        ImportedPlaylist playlist = _previewed.Should().ContainSingle().Subject;
        playlist.Name.Should().Be("Road Trip");
        playlist.Source.Should().Be(new ImportedPlaylistSource(SourceOf(kind), KeyOf(kind) + ":21"));
        playlist.Songs.Should().HaveCount(2);
        playlist.Songs[0].Should().BeEquivalentTo(new
        {
            Title = "Dancing Queen",
            Artists = new[] { "ABBA" },
            Album = "Arrival",
            Duration = TimeSpan.FromSeconds(231),
            Path = path,
        });
        playlist.Songs[1].Title.Should().Be("Get Lucky");
    }

    [TestCase(MediaServerKind.Plex)]
    [TestCase(MediaServerKind.Jellyfin)]
    public async Task PreviewAsync_LargePlaylist_ReadsEveryPage(MediaServerKind kind)
    {
        await _harness.ConnectAsync(_profile, kind);
        Testing.Http.FakeMediaServer server = _harness.ServerOf(kind);
        string[] ids = [.. Enumerable.Range(1, 450).Select(number => number.ToString(
            System.Globalization.CultureInfo.InvariantCulture))];
        foreach (string id in ids)
        {
            server.AddSong(id, "Song " + id, "Artist");
        }

        server.AddPlaylist("31", "Everything", ids);

        await Service().PreviewAsync(_profile, kind, ["31"]);

        _previewed.Single().Songs.Select(song => song.Title).Should().Equal(ids.Select(id => "Song " + id));
        server.Requests
            .Count(request => request.Contains("/items?", StringComparison.OrdinalIgnoreCase)
                && request.Contains("Start", StringComparison.Ordinal))
            .Should().Be(3);
    }

    [Test]
    public async Task PreviewAsync_MoreSongsThanAnImportTakes_IsTooLarge()
    {
        _options.MaxImportSongs = 2;
        await _harness.ConnectAsync(_profile, MediaServerKind.Subsonic);
        _harness.Subsonic.AddSong("1", "One", "A");
        _harness.Subsonic.AddSong("2", "Two", "A");
        _harness.Subsonic.AddPlaylist("p1", "First", "1");
        _harness.Subsonic.AddPlaylist("p2", "Second", "1", "2");

        StreamingResult<MediaServerImportPreview> result = await Service().PreviewAsync(
            _profile,
            MediaServerKind.Subsonic,
            ["p1", "p2"]);

        result.Value!.Preview.Status.Should().Be(PlaylistFileStatus.TooLarge);
        _previewed.Should().BeEmpty();
    }

    [Test]
    public async Task PreviewAsync_MorePlaylistsThanAnImportTakes_IsTooLargeWithoutRequests()
    {
        _options.MaxImportPlaylists = 1;
        await _harness.ConnectAsync(_profile, MediaServerKind.Plex);
        int before = _harness.Plex.Requests.Count;

        StreamingResult<MediaServerImportPreview> result = await Service().PreviewAsync(
            _profile,
            MediaServerKind.Plex,
            ["1", "2"]);

        result.Value!.Preview.Status.Should().Be(PlaylistFileStatus.TooLarge);
        _harness.Plex.Requests.Count.Should().Be(before);
    }

    [TestCase(MediaServerKind.Plex)]
    [TestCase(MediaServerKind.Jellyfin)]
    [TestCase(MediaServerKind.Emby)]
    [TestCase(MediaServerKind.Subsonic)]
    public async Task PreviewAsync_UnknownPlaylist_IsNotFound(MediaServerKind kind)
    {
        await _harness.ConnectAsync(_profile, kind);

        StreamingResult<MediaServerImportPreview> result = await Service().PreviewAsync(_profile, kind, ["404"]);

        result.Status.Should().Be(StreamingStatus.NotFound);
    }

    [Test]
    public async Task PreviewAsync_PlexVideoPlaylist_IsNotFound()
    {
        await _harness.ConnectAsync(_profile, MediaServerKind.Plex);
        _harness.Plex.VideoPlaylists.Add(new Testing.Http.FakeMediaPlaylist("9", "Films", []));

        StreamingResult<MediaServerImportPreview> result = await Service().PreviewAsync(
            _profile,
            MediaServerKind.Plex,
            ["9"]);

        result.Status.Should().Be(StreamingStatus.NotFound);
    }

    [TestCase(MediaServerKind.Plex, true)]
    [TestCase(MediaServerKind.Subsonic, true)]
    [TestCase(MediaServerKind.Jellyfin, false)]
    [TestCase(MediaServerKind.Emby, false)]
    public async Task PreviewAsync_RatedAndPlayedSongs_CountsWhatAnImportOfStatisticsTakesOver(
        MediaServerKind kind,
        bool ratings)
    {
        await _harness.ConnectAsync(_profile, kind);
        Testing.Http.FakeMediaServer server = _harness.ServerOf(kind);
        server.AddSong("1", "Rated", "A", stars: 4, playCount: 5);
        server.AddSong("2", "Rated by me", "A", stars: 2, playCount: 1);
        server.AddSong("3", "Unknown", "A", stars: 5, playCount: 9);
        server.AddSong("4", "Played before", "A", playCount: 3);
        server.AddPlaylist("p1", "First", "1", "2", "3", "4", "1");
        Guid rated = Track("Rated");
        Guid ratedByMe = Track("Rated by me", rating: 3);
        Track("Played before", importedPlays: 3);

        StreamingResult<MediaServerImportPreview> result = await Service().PreviewAsync(_profile, kind, ["p1"]);

        result.Value!.Statistics.Should().Be(new MediaServerStatistics(
            ratings,
            true,
            ratings ? 2 : 0,
            ratings ? 1 : 0,
            2,
            6));
        rated.Should().NotBe(ratedByMe);
    }

    [Test]
    public async Task ImportStatisticsAsync_Plex_TakesOverNewRatingsInStarsAndRaisesThePlays()
    {
        await _harness.ConnectAsync(_profile, MediaServerKind.Plex);
        DateTimeOffset lastPlayed = new(2026, 11, 1, 20, 0, 0, TimeSpan.Zero);
        _harness.Plex.AddSong("1", "Rated", "A", stars: 4, playCount: 5, lastPlayed: lastPlayed);
        _harness.Plex.AddSong("2", "Rated by me", "A", stars: 2);
        _harness.Plex.AddSong("3", "Fewer plays", "A", playCount: 1);
        _harness.Plex.AddSong("4", "Same song", "A", playCount: 2);
        _harness.Plex.AddSong("5", "Same song", "A", playCount: 3);
        _harness.Plex.AddPlaylist("p1", "First", "1", "2", "3");
        _harness.Plex.AddPlaylist("p2", "Second", "1", "4", "5");
        Guid rated = Track("Rated");
        Track("Rated by me", rating: 5);
        Track("Fewer plays", importedPlays: 4);
        Guid same = Track("Same song", importedPlays: 1);

        StreamingResult<MediaServerStatisticsResult> result = await Service().ImportStatisticsAsync(
            _profile,
            MediaServerKind.Plex,
            ["p1", "p2"],
            new MediaServerStatisticsParts(true, true));

        result.Value!.Status.Should().Be(PlaylistFileStatus.Ok);
        _applied.Should().BeEquivalentTo(
        [
            new ImportedTrackValues(rated, 4, 5, lastPlayed),
            new ImportedTrackValues(same, null, 5, _harness.Clock.GetUtcNow()),
        ]);
        result.Value.Statistics.Should().Be(new MediaServerStatistics(true, true, 2, 1, 2, 9));
    }

    [Test]
    public async Task ImportStatisticsAsync_OnlyRatings_LeavesThePlaysAlone()
    {
        await _harness.ConnectAsync(_profile, MediaServerKind.Subsonic);
        _harness.Subsonic.AddSong("1", "Rated", "A", stars: 3, playCount: 5);
        _harness.Subsonic.AddSong("2", "Played", "A", playCount: 5);
        _harness.Subsonic.AddPlaylist("p1", "First", "1", "2");
        Guid rated = Track("Rated");
        Track("Played");

        StreamingResult<MediaServerStatisticsResult> result = await Service().ImportStatisticsAsync(
            _profile,
            MediaServerKind.Subsonic,
            ["p1"],
            new MediaServerStatisticsParts(true, false));

        _applied.Should().BeEquivalentTo([new ImportedTrackValues(rated, 3)]);
        result.Value!.Statistics.Should().Be(new MediaServerStatistics(true, true, 1, 1, 0, 0));
    }

    [Test]
    public async Task ImportStatisticsAsync_NothingToTakeOver_StoresNothing()
    {
        await _harness.ConnectAsync(_profile, MediaServerKind.Jellyfin);
        _harness.Jellyfin.AddSong("1", "Not in the library", "A", playCount: 5);
        _harness.Jellyfin.AddPlaylist("p1", "First", "1");

        StreamingResult<MediaServerStatisticsResult> result = await Service().ImportStatisticsAsync(
            _profile,
            MediaServerKind.Jellyfin,
            ["p1"],
            new MediaServerStatisticsParts(true, true));

        result.Value!.Statistics.Should().Be(new MediaServerStatistics(false, true, 0, 0, 0, 0));
        _applied.Should().BeNull();
    }

    [Test]
    public async Task ImportStatisticsAsync_MorePlaysThanAnImportTakes_IsTooLargeAndStoresNothing()
    {
        _options.MaxLibraryImportPlays = 10;
        await _harness.ConnectAsync(_profile, MediaServerKind.Plex);
        _harness.Plex.AddSong("1", "Loved", "A", playCount: 11);
        _harness.Plex.AddPlaylist("p1", "First", "1");
        Track("Loved");

        StreamingResult<MediaServerStatisticsResult> result = await Service().ImportStatisticsAsync(
            _profile,
            MediaServerKind.Plex,
            ["p1"],
            new MediaServerStatisticsParts(true, true));

        result.Value!.Status.Should().Be(PlaylistFileStatus.TooLarge);
        _applied.Should().BeNull();
    }

    [Test]
    public async Task ImportStatisticsAsync_PlayInTheFuture_CountsNow()
    {
        await _harness.ConnectAsync(_profile, MediaServerKind.Subsonic);
        _harness.Subsonic.AddSong("1", "Song", "A", playCount: 1, lastPlayed: _harness.Clock.GetUtcNow().AddDays(3));
        _harness.Subsonic.AddPlaylist("p1", "First", "1");
        Guid song = Track("Song");

        await Service().ImportStatisticsAsync(
            _profile,
            MediaServerKind.Subsonic,
            ["p1"],
            new MediaServerStatisticsParts(true, true));

        _applied.Should().BeEquivalentTo([new ImportedTrackValues(song, null, 1, _harness.Clock.GetUtcNow())]);
    }

    private Guid? LibraryTrackOf(ImportedSong song)
    {
        return _library.TryGetValue(song.Title, out Guid id) ? id : null;
    }

    private ImportedTrackStateRow StateOf(Guid id)
    {
        return _states.GetValueOrDefault(id) ?? new ImportedTrackStateRow(id, default, null, 0);
    }

    private Guid Track(string title, int? rating = null, int importedPlays = 0)
    {
        var id = Guid.CreateVersion7();
        _library[title] = id;
        _states[id] = new ImportedTrackStateRow(id, default, rating, importedPlays);
        return id;
    }

    private string KeyOf(MediaServerKind kind)
    {
        return _harness.Get<IMediaServerCredentialProtector>()
            .Unprotect(_harness.Connections.Stored.Single(connection =>
                connection.Service == MediaServerKinds.ServiceOf(kind)).ProtectedCredential)!
            .ServerKey;
    }

    private static PlaylistSource SourceOf(MediaServerKind kind)
    {
        return MediaServerKinds.SourceOf(kind);
    }

    private MediaServerPlaylistImportService Service()
    {
        return new MediaServerPlaylistImportService(
            _harness.Get<MediaServerAccess>(),
            _imports,
            _libraryImports,
            _harness.Clock,
            Microsoft.Extensions.Options.Options.Create(_options),
            NullLogger<MediaServerPlaylistImportService>.Instance);
    }
}
