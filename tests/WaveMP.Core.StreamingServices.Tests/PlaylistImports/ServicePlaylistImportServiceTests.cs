using System.Net;
using System.Web;
using AwesomeAssertions;
using NSubstitute;
using WaveMP.Core.Playlists.Imports;
using WaveMP.Core.Playlists.Options;
using WaveMP.Core.StreamingServices.AppleMusic;
using WaveMP.Core.StreamingServices.PlaylistImports;
using WaveMP.Core.StreamingServices.Results;
using WaveMP.Core.StreamingServices.Spotify;
using WaveMP.Core.StreamingServices.Tests.Fakes;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;

namespace WaveMP.Core.StreamingServices.Tests.PlaylistImports;

/// <summary>
/// The import of the playlists of Spotify and Apple Music against simulated official APIs; the preview of the import
/// itself is a substitute that returns what it got.
/// </summary>
[TestFixture]
public class ServicePlaylistImportServiceTests
{
    private const string AppleApi = "https://api.music.apple.com/v1/";
    private const string UserToken = "music-user-token";

    private readonly Guid _profile = Guid.NewGuid();
    private StreamingHarness _harness = null!;
    private IPlaylistImportService _imports = null!;
    private IAppleMusicDeveloperTokens _developerTokens = null!;
    private PlaylistOptions _options = null!;
    private IReadOnlyList<ImportedPlaylist> _previewed = [];
    private PlaylistFileFormat? _format;

    [SetUp]
    public async Task SetUp()
    {
        _harness = new StreamingHarness();
        _harness.SetApp(_profile);
        await _harness.ConnectAsync(_profile);
        _harness.IssueTokens();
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
        _developerTokens = Substitute.For<IAppleMusicDeveloperTokens>();
        _developerTokens.GetAsync(Arg.Any<CancellationToken>()).Returns(StreamingResult<AppleMusicDeveloperToken>.Done(
            new AppleMusicDeveloperToken("developer-token", DateTimeOffset.UtcNow.AddHours(12))));
    }

    [TearDown]
    public void TearDown()
    {
        _harness.Dispose();
    }

    [Test]
    public async Task ListSpotifyAsync_FirstPage_StartsWithTheSavedSongsAndTellsWhichPlaylistsCanBeRead()
    {
        LinkedPlaylistRow imported = new(Guid.CreateVersion7(), "Road Trip (mine)", PlaylistSource.Spotify, "own1");
        _imports.ListLinkedAsync(
                _profile,
                PlaylistSource.Spotify,
                Arg.Is<IReadOnlyCollection<string>>(
                    ids => ids.SequenceEqual(new[] { "liked-songs", "own1", "theirs" })),
                Arg.Any<CancellationToken>())
            .Returns([imported]);
        _harness.OnApi("me", """{"id": "anna", "display_name": "Anna"}""");
        _harness.OnApi("me/tracks", """{"items": [], "offset": 0, "limit": 1, "total": 321}""");
        _harness.OnApi("me/playlists", """
            {"offset": 0, "limit": 2, "total": 3, "items": [
              {"id": "own1", "uri": "spotify:playlist:own1", "name": "Road Trip", "owner": {"id": "anna"},
               "items": {"total": 12}, "images": [{"url": "https://i.scdn.co/a", "width": 300}]},
              {"id": "theirs", "uri": "spotify:playlist:theirs", "name": "Hits", "owner": {"id": "spotify",
               "display_name": "Spotify"}, "items": {"total": 50}}]}
            """);

        StreamingResult<ServicePlaylistPage> result = await Service().ListSpotifyAsync(_profile, 0, 3);

        ServicePlaylistPage page = result.Value!;
        page.Items.Select(item => (item.Id, item.Kind, item.Name, item.SongCount, item.CanImport)).Should().Equal(
            ("liked-songs", ServicePlaylistKind.LikedSongs, "", 321, true),
            ("own1", ServicePlaylistKind.Playlist, "Road Trip", 12, true),
            ("theirs", ServicePlaylistKind.Playlist, "Hits", 50, false));
        page.Items[1].Imported.Should().Be(imported);
        page.Items[1].ImageUrl.Should().Be("https://i.scdn.co/a");
        page.NextOffset.Should().Be(3);
        _harness.ApiCalls.Select(call => call.PathAndQuery).Should().Contain("/v1/me/playlists?offset=0&limit=2");
    }

    [Test]
    public async Task ListSpotifyAsync_LaterPage_IsOneBehindTheListOfSpotify()
    {
        _harness.OnApi("me", """{"id": "anna"}""");
        _harness.OnApi("me/playlists", """
            {"offset": 2, "limit": 50, "total": 3, "items": [
              {"id": "last", "uri": "spotify:playlist:last", "name": "Last", "collaborative": true,
               "owner": {"id": "ben"}, "items": {"total": 1}}]}
            """);

        ServicePlaylistPage page = (await Service().ListSpotifyAsync(_profile, 3, 50)).Value!;

        page.Items.Should().ContainSingle().Which.CanImport.Should().BeTrue();
        page.NextOffset.Should().BeNull();
        _harness.ApiCalls.Select(call => call.PathAndQuery).Should().Contain("/v1/me/playlists?offset=2&limit=50");
    }

    [Test]
    public async Task PreviewSpotifyAsync_PlaylistAndSavedSongs_ReadsAllPagesWithLocalFilesButNoEpisodes()
    {
        _harness.OnApi("playlists/list1", """{"id": "list1", "uri": "spotify:playlist:list1", "name": "Road Trip"}""");
        _harness.OnApi("playlists/list1/items", request =>
        {
            string offset = HttpUtility.ParseQueryString(request.RequestUri!.Query)["offset"]!;
            return StreamingHarness.Json(offset == "0"
                ? """
                  {"offset": 0, "limit": 50, "total": 52, "items": [
                    {"item": {"type": "track", "id": "t1", "uri": "spotify:track:t1", "name": "Blood in the Cut",
                     "artists": [{"name": "K.Flay"}], "album": {"name": "Solutions"}, "duration_ms": 215000,
                     "external_ids": {"isrc": "USAB12600001"}}},
                    {"item": {"type": "episode", "id": "e1", "uri": "spotify:episode:e1", "name": "Talk",
                     "show": {"name": "Show"}, "duration_ms": 60000}},
                    {"is_local": true, "item": {"type": "track", "id": null, "uri": "spotify:local:A:B:Home:200",
                     "name": "Home", "is_local": true, "artists": [{"name": "Local Band"}], "album": {"name": "B"},
                     "duration_ms": 200000}}]}
                  """
                : """
                  {"offset": 50, "limit": 50, "total": 52, "items": [
                    {"item": {"type": "track", "id": "t2", "uri": "spotify:track:t2", "name": "Last Song",
                     "artists": [], "duration_ms": 0}}]}
                  """);
        });
        _harness.OnApi("me/tracks", """
            {"offset": 0, "limit": 50, "total": 1, "items": [
              {"track": {"id": "t3", "uri": "spotify:track:t3", "name": "Saved", "artists": [{"name": "Band"}],
               "duration_ms": 1000}}]}
            """);

        StreamingResult<PlaylistImportPreview> result = await Service().PreviewSpotifyAsync(
            _profile,
            ["list1", "liked-songs", "list1"]);

        result.IsDone.Should().BeTrue();
        _format.Should().Be(PlaylistFileFormat.Spotify);
        _previewed.Select(playlist => (playlist.Name, playlist.Source)).Should().Equal(
            ("Road Trip", new ImportedPlaylistSource(PlaylistSource.Spotify, "list1")),
            ("", new ImportedPlaylistSource(PlaylistSource.Spotify, "liked-songs")));
        _previewed[0].Songs.Should().Equal(
            new ImportedSong(
                "Blood in the Cut",
                _previewed[0].Songs[0].Artists,
                "Solutions",
                TimeSpan.FromSeconds(215),
                null,
                "USAB12600001"),
            new ImportedSong("Home", _previewed[0].Songs[1].Artists, "B", TimeSpan.FromSeconds(200)),
            new ImportedSong("Last Song", _previewed[0].Songs[2].Artists));
        _previewed[0].Songs.Select(song => string.Join(", ", song.Artists)).Should().Equal("K.Flay", "Local Band", "");
        _previewed[1].Songs.Single().Title.Should().Be("Saved");
        _harness.ApiCalls.Select(call => call.PathAndQuery).Should().Contain(
            "/v1/playlists/list1/items?offset=50&limit=50");
    }

    [Test]
    public async Task PreviewSpotifyAsync_PlaylistOfAnotherUser_IsRestricted()
    {
        _harness.OnApi("playlists/theirs", """{"id": "theirs", "uri": "spotify:playlist:theirs", "name": "Hits"}""");
        _harness.OnApi("playlists/theirs/items", """{"error": {"status": 403}}""", HttpStatusCode.Forbidden);

        StreamingResult<PlaylistImportPreview> result = await Service().PreviewSpotifyAsync(_profile, ["theirs"]);

        result.Status.Should().Be(StreamingStatus.Restricted);
        await _imports.DidNotReceiveWithAnyArgs().PreviewAsync(default, default, default!, default);
    }

    [Test]
    public async Task PreviewSpotifyAsync_MoreSongsThanAnImportTakes_IsTooLarge()
    {
        _options.MaxImportSongs = 1;
        _harness.OnApi("me/tracks", """
            {"offset": 0, "limit": 50, "total": 2, "items": [
              {"track": {"id": "t1", "uri": "spotify:track:t1", "name": "One", "artists": []}},
              {"track": {"id": "t2", "uri": "spotify:track:t2", "name": "Two", "artists": []}}]}
            """);

        StreamingResult<PlaylistImportPreview> result = await Service().PreviewSpotifyAsync(_profile, ["liked-songs"]);

        result.Value!.Status.Should().Be(PlaylistFileStatus.TooLarge);
    }

    [Test]
    public async Task ListAppleMusicAsync_Library_SendsBothTokensAndReadsThePlaylists()
    {
        _harness.Web.OnJson(AppleApi + "me/library/playlists", """
            {"next": "/v1/me/library/playlists?offset=2", "meta": {"total": 3}, "data": [
              {"id": "p.1", "type": "library-playlists", "attributes": {"name": "Road Trip",
               "artwork": {"url": "https://is1-ssl.mzstatic.com/image/{w}x{h}bb.jpg"}}},
              {"id": "p.2", "type": "library-playlists", "attributes": {"name": "Calm"}},
              {"type": "library-playlists"}]}
            """);

        StreamingResult<ServicePlaylistPage> result = await Service().ListAppleMusicAsync(
            _profile,
            UserToken,
            0,
            2);

        ServicePlaylistPage page = result.Value!;
        page.Items.Select(item => (item.Id, item.Name, item.ImageUrl, item.CanImport)).Should().Equal(
            ("p.1", "Road Trip", "https://is1-ssl.mzstatic.com/image/120x120bb.jpg", true),
            ("p.2", "Calm", null, true));
        page.NextOffset.Should().Be(2);
        SimulatedRequestHeaders().Should().Contain(("Bearer developer-token", UserToken));
    }

    [Test]
    public async Task ListAppleMusicAsync_TokenRefused_FailsTheAuthorization()
    {
        _harness.Web.OnJson(AppleApi + "me/library/playlists", "{}", HttpStatusCode.Forbidden);

        StreamingResult<ServicePlaylistPage> result = await Service().ListAppleMusicAsync(_profile, UserToken, 0, 2);

        result.Status.Should().Be(StreamingStatus.AuthorizationFailed);
    }

    [Test]
    public async Task ListAppleMusicAsync_NoMusicKitKey_IsNotConfigured()
    {
        _developerTokens.GetAsync(Arg.Any<CancellationToken>())
            .Returns(StreamingResult<AppleMusicDeveloperToken>.Failed(StreamingStatus.NotConfigured));

        StreamingResult<ServicePlaylistPage> result = await Service().ListAppleMusicAsync(_profile, UserToken, 0, 2);

        result.Status.Should().Be(StreamingStatus.NotConfigured);
        _harness.Web.Requests.Should().BeEmpty();
    }

    [Test]
    public async Task PreviewAppleMusicAsync_PlaylistWithPages_ReadsItsSongs()
    {
        _harness.Web.On(
            url => url.AbsolutePath == "/v1/me/library/playlists/p.1",
            _ => StreamingHarness.Json("""{"data": [{"id": "p.1", "attributes": {"name": "Road Trip"}}]}"""));
        _harness.Web.On(
            url => url.AbsolutePath == "/v1/me/library/playlists/p.1/tracks",
            request => StreamingHarness.Json(request.RequestUri!.Query.Contains("offset=0", StringComparison.Ordinal)
                ? """
                  {"next": "/v1/me/library/playlists/p.1/tracks?offset=100", "data": [
                    {"id": "i.1", "type": "library-songs", "attributes": {"name": "Blood in the Cut",
                     "artistName": "K.Flay", "albumName": "Solutions", "durationInMillis": 215000}}]}
                  """
                : """
                  {"data": [{"id": "i.2", "type": "library-songs", "attributes": {"name": "Calm"}}]}
                  """));
        _harness.Web.On(
            url => url.AbsolutePath == "/v1/me/library/playlists/p.empty",
            _ => StreamingHarness.Json("""{"data": [{"id": "p.empty", "attributes": {"name": "Empty"}}]}"""));

        StreamingResult<PlaylistImportPreview> result = await Service().PreviewAppleMusicAsync(
            _profile,
            UserToken,
            ["p.1", "p.empty"]);

        result.IsDone.Should().BeTrue();
        _format.Should().Be(PlaylistFileFormat.AppleMusic);
        _previewed.Select(playlist => (playlist.Name, playlist.Source!.Id, playlist.Songs.Count)).Should().Equal(
            ("Road Trip", "p.1", 2),
            ("Empty", "p.empty", 0));
        ImportedSong first = _previewed[0].Songs[0];
        (first.Title, first.Artists.Single(), first.Album, first.Duration).Should().Be(
            ("Blood in the Cut", "K.Flay", "Solutions", TimeSpan.FromSeconds(215)));
        _previewed[0].Songs[1].Artists.Should().BeEmpty();
    }

    private IEnumerable<(string Authorization, string UserToken)> SimulatedRequestHeaders()
    {
        return _harness.Web.Requests
            .Where(request => request.Url.Host == "api.music.apple.com")
            .Select(request => (request.Headers["Authorization"], request.Headers["Music-User-Token"]));
    }

    private ServicePlaylistImportService Service()
    {
        return new ServicePlaylistImportService(
            _harness.Get<ISpotifyRemote>(),
            new AppleMusicLibrary(_developerTokens, _harness.Get<IAppleMusicApiClient>()),
            _harness.Get<WaveMP.Core.StreamingServices.YouTube.IYouTubeLibrary>(),
            _imports,
            Microsoft.Extensions.Options.Options.Create(_options));
    }
}
