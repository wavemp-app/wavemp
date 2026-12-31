using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Web;
using AwesomeAssertions;
using WaveMP.Service.Dtos;
using WaveMP.Service.Tests.IntegrationTests.Extensions;
using WaveMP.Testing.Http;

namespace WaveMP.Service.Tests.IntegrationTests;

/// <summary>
/// The import of the playlists of Spotify, Apple Music and YouTube Music through the API: the list of the playlists of
/// the account, the preview of their songs and the import, which updates the playlist of an earlier import of the same
/// playlist.
/// The Web API of Spotify, the Apple Music API and the YouTube Data API are simulated; no request leaves the
/// process.
/// </summary>
[TestFixture]
[Category("Integration")]
public class ServicePlaylistImportsApiTests
{
    private const string DatabaseName = "wavemp_tests_service_service_playlist_imports";
    private const string ClientId = "0123456789abcdef0123456789abcdef";
    private const string ClientSecret = "fedcba9876543210fedcba9876543210";
    private const string RedirectUri = "http://127.0.0.1:5173/settings/streaming/spotify";
    private const string TokenUrl = "https://accounts.spotify.com/api/token";
    private const string ApiUrl = "https://api.spotify.com/v1/";
    private const string AppleApiUrl = "https://api.music.apple.com/v1/";
    private const string MusicUserToken = "music-user-token-of-anna";
    private const string GoogleClientId = "123456789012-abc123def456.apps.googleusercontent.com";
    private const string GoogleClientSecret = "GOCSPX-secret_0123-4567";
    private const string YouTubeRedirectUri = "http://localhost:5173/settings/streaming/youtube";

    private WaveMpWebApplicationFactory _factory = null!;
    private HttpClient _anonymous = null!;
    private HttpClient _admin = null!;
    private HttpClient _user = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        _factory = new WaveMpWebApplicationFactory(DatabaseName, freshDatabase: true);
        _anonymous = _factory.CreateClient();
        _admin = await _factory.CreateAdminClientAsync();
        UserDto user = await _admin.CreateUserAsync(new { name = $"Importer {HttpClientExtensions.Unique()}" });
        _user = _factory.CreateAuthorizedClient((await _anonymous.CreateSessionAsync(user.Id)).Token);
    }

    [OneTimeTearDown]
    public async Task OneTimeTearDown()
    {
        _user?.Dispose();
        _admin?.Dispose();
        _anonymous?.Dispose();
        await _factory.DeleteDatabaseAsync();
        await _factory.DisposeAsync();
    }

    [TearDown]
    public async Task TearDown()
    {
        await _user.DeleteAsync("/api/v1/me/spotify/connection");
        await _user.DeleteAsync("/api/v1/me/service-keys/Spotify");
        await _user.DeleteAsync("/api/v1/me/youtube/connection");
        await _admin.DeleteAsync("/api/v1/service-keys/AppleMusic");
        await _admin.DeleteAsync("/api/v1/service-keys/YouTube");
        _factory.StreamingServices.Reset();
    }

    [Test]
    public async Task SpotifyImport_SamePlaylistTwice_UpdatesThePlaylistOfTheFirstImport()
    {
        await ConnectSpotifyAsync();
        _factory.StreamingServices.OnJson(ApiUrl + "me", """{"id": "anna", "product": "premium"}""");
        _factory.StreamingServices.OnJson(ApiUrl + "me/tracks", """{"items": [], "total": 0}""");
        _factory.StreamingServices.OnJson(ApiUrl + "me/playlists", """
            {"offset": 0, "limit": 49, "total": 1, "items": [
              {"id": "list1", "uri": "spotify:playlist:list1", "name": "Road Trip", "owner": {"id": "anna"},
               "items": {"total": 2}}]}
            """);
        AnswerPlaylist("First Song", "Second Song");

        ServicePlaylistPageDto page = await _user.GetJsonAsync<ServicePlaylistPageDto>(
            "/api/v1/me/spotify/import-playlists");
        PlaylistImportPreviewDto preview = await PreviewSpotifyAsync("list1");
        PlaylistImportDto first = await ImportAsync(preview);

        page.Items.Select(item => (item.Id, item.Kind, item.CanImport)).Should().Equal(
            ("liked-songs", ServicePlaylistKindDto.LikedSongs, true),
            ("list1", ServicePlaylistKindDto.Playlist, true));
        preview.Format.Should().Be(PlaylistFileFormatDto.Spotify);
        PreviewedPlaylistDto previewed = preview.Playlists.Single();
        previewed.Source.Should().BeEquivalentTo(new { Service = PlaylistSourceServiceDto.Spotify, Id = "list1" });
        previewed.ExistingPlaylistId.Should().BeNull();
        previewed.Songs.Select(song => (song.Title, song.Isrc)).Should().Equal(
            ("First Song", "USAB12600001"),
            ("Second Song", "USAB12600002"));
        ImportedPlaylistDto created = first.Playlists.Single();
        created.Updated.Should().BeFalse();
        Guid playlistId = created.Playlist.Id;
        HttpResponseMessage renamed = await _user.PatchAsJsonAsync(
            $"/api/v1/me/playlists/{playlistId}",
            new { name = "Road Trip (mine)" });
        renamed.StatusCode.Should().Be(HttpStatusCode.OK, await renamed.Content.ReadAsStringAsync());

        AnswerPlaylist("Third Song", "First Song");
        ServicePlaylistPageDto again = await _user.GetJsonAsync<ServicePlaylistPageDto>(
            "/api/v1/me/spotify/import-playlists");
        PlaylistImportPreviewDto second = await PreviewSpotifyAsync("list1");
        PlaylistImportDto updated = await ImportAsync(second);

        again.Items[1].Should().BeEquivalentTo(new
        {
            ImportedPlaylistId = (Guid?)playlistId,
            ImportedPlaylistName = "Road Trip (mine)",
        });
        second.Playlists.Single().Should().BeEquivalentTo(new
        {
            Name = "Road Trip (mine)",
            ExistingPlaylistId = (Guid?)playlistId,
        });
        updated.Playlists.Single().Should().BeEquivalentTo(new { Updated = true, WantedCount = 2 });
        updated.Playlists.Single().Playlist.Id.Should().Be(playlistId);
        PageDto<PlaylistEntryDto> entries = await _user.GetJsonAsync<PageDto<PlaylistEntryDto>>(
            $"/api/v1/me/playlists/{playlistId}/tracks");
        entries.Items.Select(entry => entry.WantedTrack!.Title).Should().Equal("Third Song", "First Song");
        PageDto<PlaylistDto> playlists = await _user.GetJsonAsync<PageDto<PlaylistDto>>("/api/v1/me/playlists");
        playlists.Items.Should().ContainSingle();
    }

    [Test]
    public async Task ImportMyPlaylists_SameSourceTwice_IsRejected()
    {
        object playlist = new
        {
            name = "Twice",
            songs = new[] { new { title = "Song" } },
            source = new { service = "Spotify", id = "list1" },
        };

        HttpResponseMessage response = await _user.PostAsJsonAsync(
            "/api/v1/me/playlist-imports",
            new { playlists = new[] { playlist, playlist } });

        (await response.ShouldBeValidationProblemAsync()).Select(error => error.Field).Should().Equal("playlists");
    }

    [Test]
    public async Task PreviewSpotifyPlaylistImport_NotConnectedOrInvalidId_IsRefused()
    {
        HttpResponseMessage invalid = await _user.PostAsJsonAsync(
            "/api/v1/me/spotify/playlist-import-previews",
            new { playlistIds = new[] { "not/an/id" } });
        HttpResponseMessage notConfigured = await _user.PostAsJsonAsync(
            "/api/v1/me/spotify/playlist-import-previews",
            new { playlistIds = new[] { "liked-songs" } });

        (await invalid.ShouldBeValidationProblemAsync()).Select(error => error.Field).Should().Equal("playlistIds");
        await notConfigured.ShouldBeProblemAsync(HttpStatusCode.Conflict, "streaming.not_configured");
    }

    [Test]
    public async Task AppleMusicImport_TokenOfTheUser_IsPassedToAppleAndThePlaylistsAreRead()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        HttpResponseMessage saved = await _admin.PutAsJsonAsync(
            "/api/v1/service-keys/AppleMusic",
            new { teamId = "TEAM123456", keyId = "KEY1234567", privateKey = key.ExportPkcs8PrivateKeyPem() });
        saved.StatusCode.Should().Be(HttpStatusCode.OK, await saved.Content.ReadAsStringAsync());
        _factory.StreamingServices.On(
            url => url.AbsoluteUri.StartsWith(AppleApiUrl + "me/library/playlists", StringComparison.Ordinal),
            request => Json(request.RequestUri!.AbsolutePath switch
            {
                "/v1/me/library/playlists" => """{"data": [{"id": "p.1", "attributes": {"name": "Calm"}}]}""",
                "/v1/me/library/playlists/p.1" => """{"data": [{"id": "p.1", "attributes": {"name": "Calm"}}]}""",
                _ => """
                     {"data": [{"id": "i.1", "attributes": {"name": "Quiet", "artistName": "Band",
                      "durationInMillis": 180000}}]}
                     """,
            }));

        using HttpRequestMessage list = new(HttpMethod.Get, "/api/v1/me/apple-music/import-playlists");
        list.Headers.Add("Music-User-Token", MusicUserToken);
        HttpResponseMessage listed = await _user.SendAsync(list);
        using HttpRequestMessage previewRequest = new(
            HttpMethod.Post,
            "/api/v1/me/apple-music/playlist-import-previews")
        {
            Content = JsonContent.Create(new { playlistIds = new[] { "p.1" } }),
        };
        previewRequest.Headers.Add("Music-User-Token", MusicUserToken);
        HttpResponseMessage previewed = await _user.SendAsync(previewRequest);
        HttpResponseMessage withoutToken = await _user.GetAsync("/api/v1/me/apple-music/import-playlists");

        listed.StatusCode.Should().Be(HttpStatusCode.OK, await listed.Content.ReadAsStringAsync());
        ServicePlaylistPageDto page = (await listed.Content.ReadFromJsonAsync<ServicePlaylistPageDto>(
            HttpClientExtensions.JsonOptions))!;
        page.Items.Single().Name.Should().Be("Calm");
        previewed.StatusCode.Should().Be(HttpStatusCode.OK, await previewed.Content.ReadAsStringAsync());
        PlaylistImportPreviewDto preview = (await previewed.Content.ReadFromJsonAsync<PlaylistImportPreviewDto>(
            HttpClientExtensions.JsonOptions))!;
        preview.Format.Should().Be(PlaylistFileFormatDto.AppleMusic);
        preview.Playlists.Single().Source!.Service.Should().Be(PlaylistSourceServiceDto.AppleMusic);
        preview.Playlists.Single().Songs.Single().DurationMilliseconds.Should().Be(180_000);
        (await withoutToken.ShouldBeValidationProblemAsync()).Should().NotBeEmpty();
        _factory.StreamingServices.Requests
            .Where(request => request.Url.Host == "api.music.apple.com")
            .Should().HaveCount(3)
            .And.OnlyContain(request => request.Headers["Music-User-Token"] == MusicUserToken);
    }

    [Test]
    public async Task Preview_WhileAnotherOfTheProfileRuns_IsRefusedForThatProfileOnly()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        HttpResponseMessage saved = await _admin.PutAsJsonAsync(
            "/api/v1/service-keys/AppleMusic",
            new { teamId = "TEAM123456", keyId = "KEY1234567", privateKey = key.ExportPkcs8PrivateKeyPem() });
        saved.StatusCode.Should().Be(HttpStatusCode.OK, await saved.Content.ReadAsStringAsync());
        using ManualResetEventSlim reading = new();
        using ManualResetEventSlim answer = new();
        _factory.StreamingServices.On(
            url => url.AbsoluteUri.StartsWith(AppleApiUrl + "me/library/playlists", StringComparison.Ordinal),
            request =>
            {
                if (request.RequestUri!.AbsolutePath == "/v1/me/library/playlists/p.1")
                {
                    return Json("""{"data": [{"id": "p.1", "attributes": {"name": "Calm"}}]}""");
                }

                // The songs of the playlist: the preview waits here until the test lets it go on.
                reading.Set();
                answer.Wait(TimeSpan.FromSeconds(30));
                return Json("""
                    {"data": [{"id": "i.1", "attributes": {"name": "Quiet", "artistName": "Band",
                     "durationInMillis": 180000}}]}
                    """);
            });

        Task<HttpResponseMessage> running = PreviewAppleMusicAsync();
        reading.Wait(TimeSpan.FromSeconds(30)).Should().BeTrue("the first preview reads the songs of the playlist");
        HttpResponseMessage second = await PreviewAppleMusicAsync();
        HttpResponseMessage otherService = await _user.PostAsJsonAsync(
            "/api/v1/me/spotify/playlist-import-previews",
            new { playlistIds = new[] { "liked-songs" } });
        HttpResponseMessage otherProfile = await _admin.PostAsJsonAsync(
            "/api/v1/me/spotify/playlist-import-previews",
            new { playlistIds = new[] { "liked-songs" } });
        answer.Set();
        HttpResponseMessage first = await running;
        HttpResponseMessage afterwards = await PreviewAppleMusicAsync();

        await second.ShouldBeProblemAsync(HttpStatusCode.TooManyRequests, "request.too_many_requests");
        await otherService.ShouldBeProblemAsync(HttpStatusCode.TooManyRequests, "request.too_many_requests");
        await otherProfile.ShouldBeProblemAsync(HttpStatusCode.Conflict, "streaming.not_configured");
        first.StatusCode.Should().Be(HttpStatusCode.OK, await first.Content.ReadAsStringAsync());
        afterwards.StatusCode.Should().Be(HttpStatusCode.OK, await afterwards.Content.ReadAsStringAsync());
        // The refused previews asked Apple nothing: two previews with two requests each.
        _factory.StreamingServices.Requests.Count(request => request.Url.Host == "api.music.apple.com")
            .Should().Be(4);
    }

    [Test]
    public async Task YouTubeImport_ConnectedAccount_ImportsAndUpdatesThePlaylistAndDisconnects()
    {
        FakeYouTubeDataApi youTube = new(_factory.StreamingServices, GoogleClientId, GoogleClientSecret);
        youTube.AddVideo(
            "v1",
            "Waterloo",
            "ABBA - Topic",
            "Provided to YouTube by Polar\n\nWaterloo · ABBA\n\nWaterloo\n");
        youTube.AddVideo("v2", "Daft Punk - Get Lucky (Official Video)", "DaftPunkVEVO");
        youTube.AddVideo("v3", "Heroes", "David Bowie - Topic");
        FakeYouTubePlaylist roadTrip = youTube.AddPlaylist("PLroadtrip", "Road Trip", "v1", "v2");
        await SaveYouTubeClientAsync();
        YouTubeConnectionDto before = await _user.GetJsonAsync<YouTubeConnectionDto>("/api/v1/me/youtube/connection");
        await ConnectYouTubeAsync(youTube);

        ServicePlaylistPageDto page = await _user.GetJsonAsync<ServicePlaylistPageDto>(
            "/api/v1/me/youtube/import-playlists");
        PlaylistImportPreviewDto preview = await PreviewYouTubeAsync("PLroadtrip");
        PlaylistImportDto first = await ImportAsync(preview);
        roadTrip.VideoIds.Clear();
        roadTrip.VideoIds.AddRange(["v3", "v1"]);
        PlaylistImportPreviewDto second = await PreviewYouTubeAsync("PLroadtrip");
        PlaylistImportDto updated = await ImportAsync(second);
        HttpResponseMessage disconnected = await _user.DeleteAsync("/api/v1/me/youtube/connection");

        before.Status.Should().Be(YouTubeConnectionStatusDto.NotConnected);
        page.Items.Select(item => (item.Id, item.Kind)).Should().Equal(
            ("liked-songs", ServicePlaylistKindDto.LikedSongs),
            ("PLroadtrip", ServicePlaylistKindDto.Playlist));
        page.NextPageToken.Should().BeNull();
        preview.Format.Should().Be(PlaylistFileFormatDto.YouTube);
        preview.Playlists.Single().Source.Should().BeEquivalentTo(
            new { Service = PlaylistSourceServiceDto.YouTube, Id = "PLroadtrip" });
        preview.Playlists.Single().Songs.Select(song => (song.Title, song.Artists.Single(), song.Album))
            .Should().Equal(("Waterloo", "ABBA", "Waterloo"), ("Get Lucky", "Daft Punk", null));
        Guid playlistId = first.Playlists.Single().Playlist.Id;
        second.Playlists.Single().ExistingPlaylistId.Should().Be(playlistId);
        updated.Playlists.Single().Should().BeEquivalentTo(new { Updated = true });
        PageDto<PlaylistEntryDto> entries = await _user.GetJsonAsync<PageDto<PlaylistEntryDto>>(
            $"/api/v1/me/playlists/{playlistId}/tracks");
        entries.Items.Select(entry => entry.WantedTrack!.Title).Should().Equal("Heroes", "Waterloo");
        disconnected.StatusCode.Should().Be(HttpStatusCode.NoContent);
        youTube.Revoked.Should().ContainSingle();
        (await _user.GetJsonAsync<YouTubeConnectionDto>("/api/v1/me/youtube/connection")).Status
            .Should().Be(YouTubeConnectionStatusDto.NotConnected);
    }

    [Test]
    public async Task DeleteUser_ConnectedToYouTube_RevokesTheAccessAtGoogle()
    {
        FakeYouTubeDataApi youTube = new(_factory.StreamingServices, GoogleClientId, GoogleClientSecret);
        await SaveYouTubeClientAsync();
        UserDto leaving = await _admin.CreateUserAsync(new { name = $"Leaving {HttpClientExtensions.Unique()}" });
        CreatedSessionDto session = await _anonymous.CreateSessionAsync(leaving.Id);
        using HttpClient client = _factory.CreateAuthorizedClient(session.Token);
        await ConnectYouTubeAsync(youTube, client);

        HttpResponseMessage deleted = await _admin.DeleteAsync($"/api/v1/users/{leaving.Id}");

        deleted.StatusCode.Should().Be(HttpStatusCode.NoContent);
        youTube.Revoked.Should().ContainSingle();
    }

    [TestCase(".")]
    [TestCase("..")]
    [TestCase("...")]
    public async Task AppleMusicPreview_IdOfDotsOnly_IsInvalidAndAsksAppleNothing(string id)
    {
        using HttpRequestMessage request = new(HttpMethod.Post, "/api/v1/me/apple-music/playlist-import-previews")
        {
            Content = JsonContent.Create(new { playlistIds = new[] { id } }),
        };
        request.Headers.Add("Music-User-Token", MusicUserToken);

        HttpResponseMessage response = await _user.SendAsync(request);

        (await response.ShouldBeValidationProblemAsync()).Select(error => (error.Field, error.Code))
            .Should().Equal(("playlistIds", ValidationErrorCodeDto.InvalidFormat));
        _factory.StreamingServices.Requests.Should().BeEmpty();
    }

    [Test]
    public async Task ConnectYouTube_StateUsedAlready_IsInvalid()
    {
        FakeYouTubeDataApi youTube = new(_factory.StreamingServices, GoogleClientId, GoogleClientSecret);
        await SaveYouTubeClientAsync();
        YouTubeAuthorizationDto authorization = await _user.GetJsonAsync<YouTubeAuthorizationDto>(
            "/api/v1/me/youtube/authorization?redirectUri=" + Uri.EscapeDataString(YouTubeRedirectUri));
        string state = youTube.Authorize(authorization.Url);
        HttpResponseMessage first = await _user.PutAsJsonAsync(
            "/api/v1/me/youtube/connection",
            new { code = FakeYouTubeDataApi.ValidCode, state });

        HttpResponseMessage again = await _user.PutAsJsonAsync(
            "/api/v1/me/youtube/connection",
            new { code = FakeYouTubeDataApi.ValidCode, state });

        first.StatusCode.Should().Be(HttpStatusCode.OK, await first.Content.ReadAsStringAsync());
        await again.ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity, "streaming.authorization_invalid");
        youTube.TokenForms.Should().ContainSingle().Which["code_verifier"].Should().NotBeNullOrEmpty();
    }

    [TestCase("http://localhost:5173/youtube")]
    [TestCase("http://localhost:5173/settings/streaming/youtube/")]
    [TestCase("http://localhost:5173/settings/streaming/youtube?next=/admin")]
    [TestCase("http://anna@localhost:5173/settings/streaming/youtube")]
    [TestCase("http://localhost:5173/settings/streaming/youtube#done")]
    public async Task GetYouTubeAuthorization_ReturnAddressWithAnotherPathOrParts_IsInvalid(string redirectUri)
    {
        _ = new FakeYouTubeDataApi(_factory.StreamingServices, GoogleClientId, GoogleClientSecret);
        await SaveYouTubeClientAsync();

        HttpResponseMessage response = await _user.GetAsync(
            "/api/v1/me/youtube/authorization?redirectUri=" + Uri.EscapeDataString(redirectUri));

        (await response.ShouldBeValidationProblemAsync()).Select(error => (error.Field, error.Code))
            .Should().Equal(("redirectUri", ValidationErrorCodeDto.InvalidFormat));
    }

    [Test]
    public async Task YouTube_WithoutClientOrInvalidRequest_IsRefused()
    {
        YouTubeConnectionDto state = await _user.GetJsonAsync<YouTubeConnectionDto>("/api/v1/me/youtube/connection");
        HttpResponseMessage authorization = await _user.GetAsync(
            "/api/v1/me/youtube/authorization?redirectUri=" + Uri.EscapeDataString(YouTubeRedirectUri));
        HttpResponseMessage invalidId = await _user.PostAsJsonAsync(
            "/api/v1/me/youtube/playlist-import-previews",
            new { playlistIds = new[] { "not/an/id" } });
        HttpResponseMessage invalidToken = await _user.GetAsync(
            "/api/v1/me/youtube/import-playlists?pageToken=" + Uri.EscapeDataString("a b"));
        HttpResponseMessage notConfigured = await _user.GetAsync("/api/v1/me/youtube/import-playlists");

        state.Status.Should().Be(YouTubeConnectionStatusDto.NotConfigured);
        await authorization.ShouldBeProblemAsync(HttpStatusCode.Conflict, "streaming.not_configured");
        (await invalidId.ShouldBeValidationProblemAsync()).Select(error => error.Field).Should().Equal("playlistIds");
        (await invalidToken.ShouldBeValidationProblemAsync()).Select(error => error.Field).Should().Equal("pageToken");
        await notConfigured.ShouldBeProblemAsync(HttpStatusCode.Conflict, "streaming.not_configured");
    }

    [Test]
    public async Task TestServiceKey_YouTube_ChecksTheClientAtGoogle()
    {
        _ = new FakeYouTubeDataApi(_factory.StreamingServices, GoogleClientId, GoogleClientSecret);
        HttpResponseMessage wrong = await _admin.PutAsJsonAsync(
            "/api/v1/service-keys/YouTube",
            new { clientId = GoogleClientId, clientSecret = "GOCSPX-wrong" });
        wrong.StatusCode.Should().Be(HttpStatusCode.OK, await wrong.Content.ReadAsStringAsync());

        HttpResponseMessage rejected = await _admin.PostAsync("/api/v1/service-keys/YouTube/tests", null);
        await SaveYouTubeClientAsync();
        HttpResponseMessage working = await _admin.PostAsync("/api/v1/service-keys/YouTube/tests", null);
        HttpResponseMessage invalid = await _admin.PutAsJsonAsync(
            "/api/v1/service-keys/YouTube",
            new { clientId = "0123456789abcdef", clientSecret = GoogleClientSecret });

        (await rejected.Content.ReadFromJsonAsync<ServiceKeyDto>(HttpClientExtensions.JsonOptions))!.Failure
            .Should().Be(ServiceKeyFailureDto.Rejected);
        (await working.Content.ReadFromJsonAsync<ServiceKeyDto>(HttpClientExtensions.JsonOptions))!.Status
            .Should().Be(ServiceKeyStatusDto.Working);
        (await invalid.ShouldBeValidationProblemAsync()).Select(error => error.Field).Should().Equal("clientId");
    }

    private async Task SaveYouTubeClientAsync()
    {
        HttpResponseMessage saved = await _admin.PutAsJsonAsync(
            "/api/v1/service-keys/YouTube",
            new { clientId = GoogleClientId, clientSecret = GoogleClientSecret });
        saved.StatusCode.Should().Be(HttpStatusCode.OK, await saved.Content.ReadAsStringAsync());
    }

    private async Task ConnectYouTubeAsync(FakeYouTubeDataApi youTube, HttpClient? client = null)
    {
        client ??= _user;
        YouTubeAuthorizationDto authorization = await client.GetJsonAsync<YouTubeAuthorizationDto>(
            "/api/v1/me/youtube/authorization?redirectUri=" + Uri.EscapeDataString(YouTubeRedirectUri));
        HttpResponseMessage response = await client.PutAsJsonAsync(
            "/api/v1/me/youtube/connection",
            new { code = FakeYouTubeDataApi.ValidCode, state = youTube.Authorize(authorization.Url) });
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        (await response.Content.ReadFromJsonAsync<YouTubeConnectionDto>(HttpClientExtensions.JsonOptions))!
            .Should().BeEquivalentTo(new { Status = YouTubeConnectionStatusDto.Connected, AccountName = "Anna" });
    }

    private async Task<PlaylistImportPreviewDto> PreviewYouTubeAsync(string id)
    {
        HttpResponseMessage response = await _user.PostAsJsonAsync(
            "/api/v1/me/youtube/playlist-import-previews",
            new { playlistIds = new[] { id } });
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<PlaylistImportPreviewDto>(HttpClientExtensions.JsonOptions))!;
    }

    private void AnswerPlaylist(params string[] titles)
    {
        _factory.StreamingServices.OnJson(
            ApiUrl + "playlists/list1?",
            """{"id": "list1", "uri": "spotify:playlist:list1", "name": "Road Trip"}""");
        string items = string.Join(",", titles.Select(title =>
        {
            int number = title.StartsWith('F') ? 1 : title.StartsWith('S') ? 2 : 3;
            return $$"""
                {"item": {"type": "track", "id": "t{{number}}", "uri": "spotify:track:t{{number}}",
                 "name": "{{title}}", "artists": [{"name": "Nobody Known"}], "duration_ms": 200000,
                 "external_ids": {"isrc": "USAB1260000{{number}}"} } }
                """;
        }));
        _factory.StreamingServices.OnJson(
            ApiUrl + "playlists/list1/items",
            $$"""{"offset": 0, "limit": 50, "total": {{titles.Length}}, "items": [{{items}}]}""");
    }

    private async Task<HttpResponseMessage> PreviewAppleMusicAsync()
    {
        using HttpRequestMessage request = new(HttpMethod.Post, "/api/v1/me/apple-music/playlist-import-previews")
        {
            Content = JsonContent.Create(new { playlistIds = new[] { "p.1" } }),
        };
        request.Headers.Add("Music-User-Token", MusicUserToken);
        return await _user.SendAsync(request);
    }

    private async Task<PlaylistImportPreviewDto> PreviewSpotifyAsync(string id)
    {
        HttpResponseMessage response = await _user.PostAsJsonAsync(
            "/api/v1/me/spotify/playlist-import-previews",
            new { playlistIds = new[] { id } });
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<PlaylistImportPreviewDto>(HttpClientExtensions.JsonOptions))!;
    }

    private async Task<PlaylistImportDto> ImportAsync(PlaylistImportPreviewDto preview)
    {
        HttpResponseMessage response = await _user.PostAsJsonAsync(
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
                        isrc = song.Isrc,
                    }),
                }),
            },
            HttpClientExtensions.JsonOptions);
        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<PlaylistImportDto>(HttpClientExtensions.JsonOptions))!;
    }

    private async Task ConnectSpotifyAsync()
    {
        HttpResponseMessage app = await _user.PutAsJsonAsync(
            "/api/v1/me/service-keys/Spotify",
            new { clientId = ClientId, clientSecret = ClientSecret });
        app.StatusCode.Should().Be(HttpStatusCode.OK);
        SpotifyAuthorizationDto authorization = await _user.GetJsonAsync<SpotifyAuthorizationDto>(
            "/api/v1/me/spotify/authorization?redirectUri=" + Uri.EscapeDataString(RedirectUri));
        _factory.StreamingServices.OnJson(
            TokenUrl,
            """{"access_token": "access-token", "expires_in": 3600, "refresh_token": "refresh-token"}""");
        _factory.StreamingServices.OnJson(ApiUrl + "me", """{"id": "anna", "product": "premium"}""");
        HttpResponseMessage response = await _user.PutAsJsonAsync(
            "/api/v1/me/spotify/connection",
            new { code = "code", state = HttpUtility.ParseQueryString(authorization.Url.Query)["state"] });
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    private static HttpResponseMessage Json(string json)
    {
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json"),
        };
    }
}
