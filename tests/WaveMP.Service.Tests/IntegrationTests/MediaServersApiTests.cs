using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using AwesomeAssertions;
using WaveMP.Service.Dtos;
using WaveMP.Service.Tests.IntegrationTests.Extensions;
using WaveMP.Testing.Files;
using WaveMP.Testing.Http;
using WaveMP.Testing.Media;

namespace WaveMP.Service.Tests.IntegrationTests;

/// <summary>
/// The import of the playlists of Plex, Jellyfin, Emby and Subsonic servers through the API with a small library of
/// synthetic media: connecting a server, listing and previewing its playlists, the import that updates the playlist
/// of an earlier import, taking over ratings and plays, the test of the connection and disconnecting. The media
/// servers are simulated; no request leaves the process.
/// </summary>
[TestFixture]
[Category("Integration")]
public class MediaServersApiTests
{
    private const string DatabaseName = "wavemp_tests_service_media_servers";
    private const string Path = "/api/v1/me/media-servers";
    private const string PlexUrl = "http://plex.home:32400/";
    private const string PlexToken = "plex-token-of-anna";
    private const string JellyfinUrl = "http://jellyfin.home:8096/";
    private const string ApiKey = "0123456789abcdef0123456789abcdef";
    private const string SubsonicUrl = "https://music.example.com/navidrome/";
    private const string SubsonicPassword = "open sesame";

    /// <summary>
    /// The length of the songs of the library, which the songs of the servers share to be found by their tags.
    /// </summary>
    private const int Seconds = 1;

    private static readonly DateTimeOffset _played = new(2026, 11, 2, 18, 30, 0, TimeSpan.Zero);

    private TemporaryDirectory _media = null!;
    private WaveMpWebApplicationFactory _factory = null!;
    private HttpClient _anonymous = null!;
    private HttpClient _admin = null!;
    private FakePlexServer _plex = null!;
    private FakeJellyfinServer _jellyfin = null!;
    private FakeSubsonicServer _subsonic = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        _media = new TemporaryDirectory();
        await CreateTrackAsync("Alpha", "One", "First");
        await CreateTrackAsync("Beta", "Two", "Second");
        _factory = new WaveMpWebApplicationFactory(DatabaseName, freshDatabase: true, mediaPath: _media.Path);
        _anonymous = _factory.CreateClient();
        _admin = await _factory.CreateAdminClientAsync();
        HttpResponseMessage response = await _admin.PostAsync("/api/v1/scans", null);
        ScanDto queued = (await response.Content.ReadFromJsonAsync<ScanDto>(HttpClientExtensions.JsonOptions))!;
        (await _admin.WaitForScanAsync(queued.Id)).Status.Should().Be(JobRunStatusDto.Succeeded);
    }

    [OneTimeTearDown]
    public async Task OneTimeTearDown()
    {
        _admin?.Dispose();
        _anonymous?.Dispose();
        await _factory.DeleteDatabaseAsync();
        await _factory.DisposeAsync();
        _media.Dispose();
    }

    [SetUp]
    public void SetUp()
    {
        _factory.MediaServers.Reset();
        _plex = new FakePlexServer(_factory.MediaServers, PlexUrl, PlexToken);
        _jellyfin = new FakeJellyfinServer(_factory.MediaServers, JellyfinUrl, ApiKey);
        _subsonic = new FakeSubsonicServer(_factory.MediaServers, SubsonicUrl, "anna", SubsonicPassword);
    }

    [Test]
    public async Task PlexImport_SamePlaylistTwice_FindsTheSongsByTheirFileAndUpdatesThePlaylist()
    {
        using HttpClient user = await CreateListenerAsync();
        _plex.AddSong("101", "Renamed on Plex", "Someone", path: "/data/music/Alpha/One/First.mp3", stars: 4);
        _plex.AddSong("102", "Second", "Beta", "Two", Seconds);
        _plex.AddSong("103", "Missing Song", "Nobody");
        _plex.AddPlaylist("7", "Road Trip", "101", "102", "103");

        MediaServerDto connected = await ConnectAsync(
            user,
            "Plex",
            new { address = "plex.home:32400", secret = PlexToken });
        MediaServersDto servers = await user.GetJsonAsync<MediaServersDto>(Path);
        ServicePlaylistPageDto page = await user.GetJsonAsync<ServicePlaylistPageDto>(Path + "/Plex/import-playlists");
        PlaylistImportPreviewDto preview = await PreviewAsync(user, "Plex", "7");
        PlaylistImportDto first = await ImportAsync(user, preview);

        connected.Should().BeEquivalentTo(new
        {
            Kind = MediaServerKindDto.Plex,
            Status = MediaServerConnectionStatusDto.Connected,
            ServerName = "Living Room",
            AccountName = (string?)null,
            OffersRatings = true,
            OffersPlayCounts = true,
        });
        servers.Servers.Select(server => (server.Kind, server.Status)).Should().Equal(
            (MediaServerKindDto.Plex, MediaServerConnectionStatusDto.Connected),
            (MediaServerKindDto.Jellyfin, MediaServerConnectionStatusDto.NotConnected),
            (MediaServerKindDto.Emby, MediaServerConnectionStatusDto.NotConnected),
            (MediaServerKindDto.Subsonic, MediaServerConnectionStatusDto.NotConnected));
        (await user.GetStringAsync(Path)).Should().NotContain("plex.home").And.NotContain(PlexToken);
        page.Items.Single().Should().BeEquivalentTo(
            new { Id = "7", Name = "Road Trip", SongCount = 3, CanImport = true });
        page.NextOffset.Should().BeNull();
        preview.Format.Should().Be(PlaylistFileFormatDto.Plex);
        PreviewedPlaylistDto previewed = preview.Playlists.Single();
        previewed.Source!.Service.Should().Be(PlaylistSourceServiceDto.Plex);
        previewed.Source.Id.Should().MatchRegex("^[0-9a-f]{16}:7$");
        previewed.Songs.Select(song => song.Status).Should().Equal(
            ImportSongStatusDto.InLibrary,
            ImportSongStatusDto.InLibrary,
            ImportSongStatusDto.Missing);
        preview.Statistics.Should().BeEquivalentTo(new
        {
            OffersRatings = true,
            OffersPlayCounts = true,
            RatingCount = 1,
            NewRatingCount = 1,
            PlayedSongCount = 0,
            PlayCount = 0,
        });
        Guid playlistId = first.Playlists.Single().Playlist.Id;

        _plex.Playlists[0].SongIds.Reverse();
        PlaylistImportPreviewDto again = await PreviewAsync(user, "Plex", "7");
        PlaylistImportDto updated = await ImportAsync(user, again);

        again.Playlists.Single().ExistingPlaylistId.Should().Be(playlistId);
        updated.Playlists.Single().Should().BeEquivalentTo(new { Updated = true });
        updated.Playlists.Single().Playlist.Id.Should().Be(playlistId);
        (await user.GetJsonAsync<ServicePlaylistPageDto>(Path + "/Plex/import-playlists")).Items.Single()
            .ImportedPlaylistId.Should().Be(playlistId);
        _factory.MediaServers.Requests.Should().OnlyContain(request =>
            request.Headers["X-Plex-Token"] == PlexToken && !request.Url.Query.Contains(PlexToken));
    }

    [Test]
    public async Task SubsonicStatistics_RatingsAndPlays_AreTakenOverOnceAndPlaysAreNeverReduced()
    {
        using HttpClient user = await CreateListenerAsync();
        _subsonic.AddSong("s1", "First", "Alpha", "One", Seconds, stars: 5, playCount: 3, lastPlayed: _played);
        _subsonic.AddSong("s2", "Second", "Beta", "Two", Seconds, playCount: 2, lastPlayed: _played);
        _subsonic.AddPlaylist("pl-1", "Favourites", "s1", "s2");
        await ConnectAsync(
            user,
            "Subsonic",
            new { address = SubsonicUrl, userName = "anna", secret = SubsonicPassword });

        MediaServerStatisticsDto imported = await ImportStatisticsAsync(user, "Subsonic", "pl-1");
        _subsonic.Songs["s1"] = _subsonic.Songs["s1"] with { Stars = 1, PlayCount = 1 };
        MediaServerStatisticsDto again = await ImportStatisticsAsync(user, "Subsonic", "pl-1");

        imported.Should().BeEquivalentTo(new
        {
            RatingCount = 1,
            NewRatingCount = 1,
            PlayedSongCount = 2,
            PlayCount = 5,
        });
        again.Should().BeEquivalentTo(new { NewRatingCount = 0, PlayedSongCount = 0, PlayCount = 0 });
        PageDto<TrackDto> tracks = await user.GetJsonAsync<PageDto<TrackDto>>("/api/v1/tracks?limit=100");
        tracks.Items.Single(track => track.Title == "First").Rating.Should().Be(5);
        PageDto<PlayHistoryEntryDto> history = await user.GetJsonAsync<PageDto<PlayHistoryEntryDto>>(
            "/api/v1/me/history?limit=100");
        history.Items.Should().HaveCount(5).And.OnlyContain(entry => entry.Imported && entry.PlayedAt == _played);
        _factory.MediaServers.Requests.Should().NotContain(request =>
            request.Url.Query.Contains("sesame", StringComparison.Ordinal));
    }

    [Test]
    public async Task JellyfinStatistics_OnlyRatings_TakesOverNothing()
    {
        using HttpClient user = await CreateListenerAsync();
        _jellyfin.AddSong("j1", "First", "Alpha", "One", Seconds, playCount: 4);
        _jellyfin.AddPlaylist("abc", "Mix", "j1");
        await ConnectAsync(user, "Jellyfin", new { address = JellyfinUrl, userName = "Anna", secret = ApiKey });

        HttpResponseMessage response = await user.PostAsJsonAsync(
            Path + "/Jellyfin/statistics-imports",
            new { playlistIds = new[] { "abc" }, ratings = true, playCounts = false });

        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        MediaServerStatisticsDto statistics = (await response.Content.ReadFromJsonAsync<MediaServerStatisticsDto>(
            HttpClientExtensions.JsonOptions))!;
        statistics.Should().BeEquivalentTo(new { OffersRatings = false, RatingCount = 0, PlayCount = 0 });
    }

    [Test]
    public async Task ConnectMyMediaServer_Refusals_AnswerTheirCodes()
    {
        using HttpClient user = await CreateListenerAsync();

        HttpResponseMessage rejected = await user.PutAsJsonAsync(
            Path + "/Plex",
            new { address = PlexUrl, secret = "wrong" });
        HttpResponseMessage unknownUser = await user.PutAsJsonAsync(
            Path + "/Jellyfin",
            new { address = JellyfinUrl, userName = "Bob", secret = ApiKey });
        HttpResponseMessage unreachable = await user.PutAsJsonAsync(
            Path + "/Plex",
            new { address = "http://nowhere.home:32400", secret = PlexToken });
        HttpResponseMessage invalid = await user.PutAsJsonAsync(
            Path + "/Subsonic",
            new { address = "ftp://music", secret = "x" });
        HttpResponseMessage unknownKind = await user.PutAsJsonAsync(
            Path + "/Kodi",
            new { address = PlexUrl, secret = "x" });
        _subsonic.TokenUnsupported = true;
        HttpResponseMessage unsupported = await user.PutAsJsonAsync(
            Path + "/Subsonic",
            new { address = SubsonicUrl, userName = "anna", secret = SubsonicPassword });

        await rejected.ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity, "streaming.credentials_rejected");
        await unknownUser.ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity, "streaming.user_not_found");
        await unreachable.ShouldBeProblemAsync(HttpStatusCode.ServiceUnavailable, "streaming.server_unreachable");
        (await invalid.ShouldBeValidationProblemAsync()).Select(error => error.Field)
            .Should().BeEquivalentTo("address", "userName");
        (await unknownKind.ShouldBeValidationProblemAsync()).Should().NotBeEmpty();
        await unsupported.ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity, "streaming.sign_in_unsupported");
        (await user.GetJsonAsync<MediaServersDto>(Path)).Servers
            .Should().OnlyContain(server => server.Status == MediaServerConnectionStatusDto.NotConnected);
    }

    [Test]
    public async Task TestAndDisconnect_RevokedToken_FailsAndDisconnectingDeletesTheConnection()
    {
        using HttpClient user = await CreateListenerAsync();
        await ConnectAsync(user, "Plex", new { address = PlexUrl, secret = PlexToken });
        _plex.Token = "revoked";

        HttpResponseMessage tested = await user.PostAsync(Path + "/Plex/tests", null);
        HttpResponseMessage list = await user.GetAsync(Path + "/Plex/import-playlists");
        HttpResponseMessage disconnected = await user.DeleteAsync(Path + "/Plex");
        HttpResponseMessage again = await user.DeleteAsync(Path + "/Plex");
        HttpResponseMessage notConnected = await user.PostAsJsonAsync(
            Path + "/Plex/playlist-import-previews",
            new { playlistIds = new[] { "7" } });
        HttpResponseMessage invalidId = await user.PostAsJsonAsync(
            Path + "/Plex/playlist-import-previews",
            new { playlistIds = new[] { "../library" } });

        tested.StatusCode.Should().Be(HttpStatusCode.OK, await tested.Content.ReadAsStringAsync());
        (await tested.Content.ReadFromJsonAsync<MediaServerDto>(HttpClientExtensions.JsonOptions))!.Status
            .Should().Be(MediaServerConnectionStatusDto.AuthorizationFailed);
        await list.ShouldBeProblemAsync(HttpStatusCode.Conflict, "streaming.authorization_failed");
        disconnected.StatusCode.Should().Be(HttpStatusCode.NoContent);
        await again.ShouldBeProblemAsync(HttpStatusCode.NotFound, "streaming.not_connected");
        await notConnected.ShouldBeProblemAsync(HttpStatusCode.Conflict, "streaming.not_connected");
        (await invalidId.ShouldBeValidationProblemAsync()).Select(error => error.Field).Should().Equal("playlistIds");
    }

    [TestCase("http://localhost:32400")]
    [TestCase("127.0.0.1:32400")]
    [TestCase("http://[::1]:4533")]
    [TestCase("http://2130706433:32400")]
    [TestCase("http://[::ffff:127.0.0.1]:32400")]
    [TestCase("http://169.254.169.254")]
    public async Task ConnectMyMediaServer_AddressOfTheServerItself_IsInvalidAndSendsNothing(string address)
    {
        using HttpClient user = await CreateListenerAsync();

        HttpResponseMessage response = await user.PutAsJsonAsync(
            Path + "/Plex",
            new { address, secret = PlexToken });

        (await response.ShouldBeValidationProblemAsync()).Select(error => (error.Field, error.Code))
            .Should().Equal(("address", ValidationErrorCodeDto.InvalidFormat));
        _factory.MediaServers.Requests.Should().BeEmpty();
    }

    [TestCase(".")]
    [TestCase("..")]
    [TestCase("...")]
    public async Task PreviewAndStatistics_IdOfDotsOnly_IsInvalid(string id)
    {
        using HttpClient user = await CreateListenerAsync();
        await ConnectAsync(user, "Plex", new { address = PlexUrl, secret = PlexToken });
        int before = _factory.MediaServers.Requests.Count;

        HttpResponseMessage preview = await user.PostAsJsonAsync(
            Path + "/Plex/playlist-import-previews",
            new { playlistIds = new[] { id } });
        HttpResponseMessage statistics = await user.PostAsJsonAsync(
            Path + "/Plex/statistics-imports",
            new { playlistIds = new[] { id } });

        (await preview.ShouldBeValidationProblemAsync()).Select(error => (error.Field, error.Code))
            .Should().Equal(("playlistIds", ValidationErrorCodeDto.InvalidFormat));
        (await statistics.ShouldBeValidationProblemAsync()).Select(error => (error.Field, error.Code))
            .Should().Equal(("playlistIds", ValidationErrorCodeDto.InvalidFormat));
        _factory.MediaServers.Requests.Count.Should().Be(before);
    }

    [Test]
    public async Task Preview_MoreThan500Ids_IsRefusedWithTheirLimit()
    {
        using HttpClient user = await CreateListenerAsync();
        await ConnectAsync(user, "Plex", new { address = PlexUrl, secret = PlexToken });
        int before = _factory.MediaServers.Requests.Count;
        string[] ids = [.. Enumerable.Range(0, 501).Select(index => index == 0 ? ".." : $"{index}")];

        HttpResponseMessage response = await user.PostAsJsonAsync(
            Path + "/Plex/playlist-import-previews",
            new { playlistIds = ids });

        (await response.ShouldBeValidationProblemAsync()).Should().Contain(error =>
            error.Field == "playlistIds" && error.Code == ValidationErrorCodeDto.MaxItems && error.Max == 500);
        _factory.MediaServers.Requests.Count.Should().Be(before);
    }

    [Test]
    public async Task Requests_WithAnApiKey_MayListButNotConnect()
    {
        using HttpClient user = await CreateListenerAsync();
        HttpResponseMessage created = await user.PostAsJsonAsync(
            "/api/v1/me/api-keys",
            new { name = "Tool", permissions = new[] { "ReadLibrary", "ManageCollection" } },
            HttpClientExtensions.JsonOptions);
        created.StatusCode.Should().Be(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        CreatedApiKeyDto key = (await created.Content.ReadFromJsonAsync<CreatedApiKeyDto>(
            HttpClientExtensions.JsonOptions))!;
        using HttpClient tool = _factory.CreateClient();
        tool.DefaultRequestHeaders.Add("X-API-Key", key.Key);

        HttpResponseMessage listed = await tool.GetAsync(Path);
        HttpResponseMessage connect = await tool.PutAsJsonAsync(
            Path + "/Plex",
            new { address = PlexUrl, secret = PlexToken });

        listed.StatusCode.Should().Be(HttpStatusCode.OK, await listed.Content.ReadAsStringAsync());
        await connect.ShouldBeProblemAsync(HttpStatusCode.Forbidden, "auth.forbidden");
        _plex.Requests.Should().BeEmpty();
    }

    [Test]
    public async Task ConnectAndTest_MoreThanTenTimesInAMinute_AreRefusedForTheProfile()
    {
        using HttpClient user = await CreateListenerAsync();
        using HttpClient other = await CreateListenerAsync();
        await ConnectAsync(user, "Plex", new { address = PlexUrl, secret = PlexToken });

        for (int attempt = 2; attempt <= 5; attempt++)
        {
            HttpResponseMessage wrong = await user.PutAsJsonAsync(
                Path + "/Jellyfin",
                new { address = JellyfinUrl, userName = "Anna", secret = "wrong" });
            wrong.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, "attempt {0}", attempt);
        }

        for (int attempt = 6; attempt <= 10; attempt++)
        {
            HttpResponseMessage tested = await user.PostAsync(Path + "/Plex/tests", null);
            tested.StatusCode.Should().Be(HttpStatusCode.OK, "attempt {0}", attempt);
        }

        int requestsBefore = _plex.Requests.Count;
        HttpResponseMessage connect = await user.PutAsJsonAsync(
            Path + "/Plex",
            new { address = PlexUrl, secret = PlexToken });
        HttpResponseMessage test = await user.PostAsync(Path + "/Plex/tests", null);
        int requestsAfter = _plex.Requests.Count;
        HttpResponseMessage listed = await user.GetAsync(Path);
        HttpResponseMessage otherProfile = await other.PutAsJsonAsync(
            Path + "/Plex",
            new { address = PlexUrl, secret = PlexToken });

        await connect.ShouldBeProblemAsync(HttpStatusCode.TooManyRequests, "request.too_many_requests");
        await test.ShouldBeProblemAsync(HttpStatusCode.TooManyRequests, "request.too_many_requests");
        int.Parse(connect.Headers.GetValues("Retry-After").Single(), CultureInfo.InvariantCulture)
            .Should().BeInRange(1, 60);
        // The refused requests did not reach the media server.
        requestsAfter.Should().Be(requestsBefore);
        listed.StatusCode.Should().Be(HttpStatusCode.OK);
        otherProfile.StatusCode.Should().Be(HttpStatusCode.OK, await otherProfile.Content.ReadAsStringAsync());
    }

    private async Task<HttpClient> CreateListenerAsync()
    {
        UserDto user = await _admin.CreateUserAsync(new { name = $"Listener {HttpClientExtensions.Unique()}" });
        return _factory.CreateAuthorizedClient((await _anonymous.CreateSessionAsync(user.Id)).Token);
    }

    private static async Task<MediaServerDto> ConnectAsync(HttpClient user, string kind, object login)
    {
        HttpResponseMessage response = await user.PutAsJsonAsync($"{Path}/{kind}", login);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<MediaServerDto>(HttpClientExtensions.JsonOptions))!;
    }

    private static async Task<PlaylistImportPreviewDto> PreviewAsync(HttpClient user, string kind, string id)
    {
        HttpResponseMessage response = await user.PostAsJsonAsync(
            $"{Path}/{kind}/playlist-import-previews",
            new { playlistIds = new[] { id } });
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<PlaylistImportPreviewDto>(
            HttpClientExtensions.JsonOptions))!;
    }

    private static async Task<MediaServerStatisticsDto> ImportStatisticsAsync(
        HttpClient user,
        string kind,
        string id)
    {
        HttpResponseMessage response = await user.PostAsJsonAsync(
            $"{Path}/{kind}/statistics-imports",
            new { playlistIds = new[] { id } });
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<MediaServerStatisticsDto>(
            HttpClientExtensions.JsonOptions))!;
    }

    private static async Task<PlaylistImportDto> ImportAsync(HttpClient user, PlaylistImportPreviewDto preview)
    {
        HttpResponseMessage response = await user.PostAsJsonAsync(
            "/api/v1/me/playlist-imports",
            new
            {
                playlists = preview.Playlists.Select(playlist => new
                {
                    name = playlist.Name,
                    source = playlist.Source,
                    songs = playlist.Songs.Select(song => new
                    {
                        title = song.Title,
                        artists = song.Artists,
                        album = song.Album,
                        durationMilliseconds = song.DurationMilliseconds,
                        path = song.Path,
                    }),
                }),
            },
            HttpClientExtensions.JsonOptions);
        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<PlaylistImportDto>(HttpClientExtensions.JsonOptions))!;
    }

    private async Task CreateTrackAsync(string artist, string album, string title)
    {
        await TestMediaGenerator.CreateAudioAsync(
            _media.Combine($"{artist}/{album}/{title}.mp3"),
            AudioFormat.Mp3,
            new TestTags { Title = title, Artist = artist, Album = album });
    }
}
