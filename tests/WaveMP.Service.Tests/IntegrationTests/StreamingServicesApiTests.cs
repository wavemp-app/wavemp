using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Web;
using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WaveMP.Data;
using WaveMP.Data.Entities;
using WaveMP.Service.Dtos;
using WaveMP.Service.Tests.IntegrationTests.Extensions;

namespace WaveMP.Service.Tests.IntegrationTests;

/// <summary>
/// The streaming services through the API: every profile connects its own Spotify account with its own developer app
/// and controls the playback there; Apple Music gets developer tokens signed with the MusicKit key of the server. The
/// accounts service and Web API of Spotify and the API of Apple Music are simulated; no request leaves the process.
/// </summary>
[TestFixture]
[Category("Integration")]
public class StreamingServicesApiTests
{
    private const string DatabaseName = "wavemp_tests_service_streaming_services";
    private const string ClientId = "0123456789abcdef0123456789abcdef";
    private const string ClientSecret = "fedcba9876543210fedcba9876543210";
    private const string RedirectUri = "http://127.0.0.1:5173/settings/streaming/spotify";
    private const string TokenUrl = "https://accounts.spotify.com/api/token";
    private const string ApiUrl = "https://api.spotify.com/v1/";

    private WaveMpWebApplicationFactory _factory = null!;
    private HttpClient _anonymous = null!;
    private HttpClient _admin = null!;
    private HttpClient _user = null!;
    private HttpClient _other = null!;
    private Guid _userId;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        _factory = new WaveMpWebApplicationFactory(DatabaseName, freshDatabase: true);
        _anonymous = _factory.CreateClient();
        _admin = await _factory.CreateAdminClientAsync();
        UserDto user = await _admin.CreateUserAsync(new { name = $"Listener {HttpClientExtensions.Unique()}" });
        _userId = user.Id;
        _user = _factory.CreateAuthorizedClient((await _anonymous.CreateSessionAsync(user.Id)).Token);
        UserDto other = await _admin.CreateUserAsync(new { name = $"Other {HttpClientExtensions.Unique()}" });
        _other = _factory.CreateAuthorizedClient((await _anonymous.CreateSessionAsync(other.Id)).Token);
    }

    [OneTimeTearDown]
    public async Task OneTimeTearDown()
    {
        _other?.Dispose();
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
        await _other.DeleteAsync("/api/v1/me/service-keys/Spotify");
        await _admin.DeleteAsync("/api/v1/service-keys/AppleMusic");
        _factory.StreamingServices.Reset();
    }

    [Test]
    public async Task Endpoints_WithoutSession_AreUnauthorized()
    {
        foreach (string path in (string[])
        [
            "/api/v1/me/streaming-services",
            "/api/v1/me/service-keys",
            "/api/v1/me/spotify/player",
            "/api/v1/me/apple-music/developer-token",
        ])
        {
            await (await _anonymous.GetAsync(path))
                .ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "auth.unauthorized");
        }
    }

    [Test]
    public async Task GetMyStreamingServices_NothingSetUp_IsNotConfiguredAndAppleMusicIsUnavailable()
    {
        StreamingServicesDto services = await _user.GetJsonAsync<StreamingServicesDto>("/api/v1/me/streaming-services");

        services.Spotify.Status.Should().Be(SpotifyConnectionStatusDto.NotConfigured);
        services.AppleMusic.Available.Should().BeFalse();
        await (await _user.GetAsync("/api/v1/me/spotify/player"))
            .ShouldBeProblemAsync(HttpStatusCode.Conflict, "streaming.not_configured");
        await (await _user.GetAsync("/api/v1/me/apple-music/developer-token"))
            .ShouldBeProblemAsync(HttpStatusCode.Conflict, "streaming.not_configured");
    }

    [Test]
    public async Task SaveMyServiceKey_SpotifyApp_IsStoredEncryptedForThisProfileOnly()
    {
        HttpResponseMessage response = await _user.PutAsJsonAsync(
            "/api/v1/me/service-keys/Spotify",
            new { clientId = ClientId, clientSecret = ClientSecret });
        string body = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK, body);
        body.Should().NotContain(ClientSecret).And.NotContain(ClientId);
        ServiceKeysDto mine = await _user.GetJsonAsync<ServiceKeysDto>("/api/v1/me/service-keys");
        mine.Services.Should().ContainSingle().Which.Status.Should().Be(ServiceKeyStatusDto.NotTested);
        mine.Services[0].Fields.Select(field => (field.Field, field.IsSet)).Should().Equal(
            (ServiceKeyFieldDto.ClientId, true),
            (ServiceKeyFieldDto.ClientSecret, true));
        (await _other.GetJsonAsync<ServiceKeysDto>("/api/v1/me/service-keys")).Services.Single().Status
            .Should().Be(ServiceKeyStatusDto.NotSet);
        (await _admin.GetJsonAsync<ServiceKeysDto>("/api/v1/service-keys")).Services
            .Select(service => service.Service).Should().NotContain(ExternalServiceDto.Spotify);
        await using AsyncServiceScope scope = _factory.Services.CreateAsyncScope();
        ServiceKey stored = await scope.ServiceProvider.GetRequiredService<WaveMpDbContext>().ServiceKeys
            .SingleAsync(key => key.Service == ExternalService.Spotify);
        stored.UserId.Should().Be(_userId);
        stored.ProtectedValues.Should().NotContain(ClientSecret);
        (await _user.GetJsonAsync<StreamingServicesDto>("/api/v1/me/streaming-services")).Spotify.Status
            .Should().Be(SpotifyConnectionStatusDto.NotConnected);
    }

    [Test]
    public async Task SaveMyServiceKey_ServiceOfTheServerOrInvalidValue_IsRejected()
    {
        HttpResponseMessage server = await _user.PutAsJsonAsync(
            "/api/v1/me/service-keys/FanartTv",
            new { apiKey = "abc" });
        HttpResponseMessage invalid = await _user.PutAsJsonAsync(
            "/api/v1/me/service-keys/Spotify",
            new { clientId = "id with spaces", clientSecret = ClientSecret });

        (await server.ShouldBeValidationProblemAsync()).Select(error => error.Field).Should().Equal("service");
        (await invalid.ShouldBeValidationProblemAsync()).Select(error => (error.Field, error.Code))
            .Should().Equal(("clientId", ValidationErrorCodeDto.InvalidFormat));
    }

    [Test]
    public async Task TestMyServiceKey_SpotifyAcceptsTheApp_IsWorking()
    {
        await SaveAppAsync();
        _factory.StreamingServices.OnJson(TokenUrl, """{"access_token": "app", "expires_in": 3600}""");

        HttpResponseMessage response = await _user.PostAsync("/api/v1/me/service-keys/Spotify/tests", null);

        (await response.Content.ReadFromJsonAsync<ServiceKeyDto>(HttpClientExtensions.JsonOptions))!.Status
            .Should().Be(ServiceKeyStatusDto.Working);
        string basic = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{ClientId}:{ClientSecret}"));
        _factory.StreamingServices.Requests.Single().Headers["Authorization"].Should().Be("Basic " + basic);
    }

    [Test]
    public async Task ConnectSpotify_AnswerOfSpotify_ConnectsTheAccountOfTheProfile()
    {
        await SaveAppAsync();
        SpotifyAuthorizationDto authorization = await _user.GetJsonAsync<SpotifyAuthorizationDto>(
            "/api/v1/me/spotify/authorization?redirectUri=" + Uri.EscapeDataString(RedirectUri));
        System.Collections.Specialized.NameValueCollection query =
            HttpUtility.ParseQueryString(authorization.Url.Query);
        query["client_id"].Should().Be(ClientId);
        query["redirect_uri"].Should().Be(RedirectUri);
        AnswerTokens();
        _factory.StreamingServices.OnJson(
            ApiUrl + "me",
            """{"id": "anna", "display_name": "Anna", "product": "premium"}""");

        HttpResponseMessage response = await _user.PutAsJsonAsync(
            "/api/v1/me/spotify/connection",
            new { code = "the-code", state = query["state"] });

        string body = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(HttpStatusCode.OK, body);
        body.Should().NotContain("refresh-token").And.NotContain("access-token");
        SpotifyConnectionDto connection = (await response.Content.ReadFromJsonAsync<SpotifyConnectionDto>(
            HttpClientExtensions.JsonOptions))!;
        connection.Status.Should().Be(SpotifyConnectionStatusDto.Connected);
        connection.AccountName.Should().Be("Anna");
        connection.Premium.Should().BeTrue();
        await using AsyncServiceScope scope = _factory.Services.CreateAsyncScope();
        StreamingConnection stored = await scope.ServiceProvider.GetRequiredService<WaveMpDbContext>()
            .StreamingConnections.SingleAsync(entry => entry.UserId == _userId);
        stored.ProtectedCredential.Should().NotContain("refresh-token");

        // The state of one profile does not connect another one, and a state works only once.
        await (await _other.PutAsJsonAsync(
                "/api/v1/me/spotify/connection",
                new { code = "the-code", state = query["state"] }))
            .ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity, "streaming.authorization_invalid");
        await (await _user.PutAsJsonAsync(
                "/api/v1/me/spotify/connection",
                new { code = "the-code", state = query["state"] }))
            .ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity, "streaming.authorization_invalid");
    }

    [Test]
    public async Task ConnectSpotify_ForeignState_IsInvalid()
    {
        await SaveAppAsync();

        HttpResponseMessage response = await _user.PutAsJsonAsync(
            "/api/v1/me/spotify/connection",
            new { code = "code", state = "forged" });

        await response.ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity, "streaming.authorization_invalid");
        _factory.StreamingServices.Requests.Should().BeEmpty();
    }

    [TestCase("not an address")]
    [TestCase("ftp://127.0.0.1/callback")]
    [TestCase("/spotify/callback")]
    [TestCase("http://127.0.0.1:5173/spotify/callback")]
    [TestCase("http://127.0.0.1:5173/settings/streaming/spotify/")]
    [TestCase("http://127.0.0.1:5173/settings/streaming/spotify?next=/admin")]
    [TestCase("https://anna@music.example/settings/streaming/spotify")]
    public async Task GetSpotifyAuthorization_InvalidRedirectAddress_IsRejected(string redirectUri)
    {
        await SaveAppAsync();

        HttpResponseMessage response = await _user.GetAsync(
            "/api/v1/me/spotify/authorization?redirectUri=" + Uri.EscapeDataString(redirectUri));

        (await response.ShouldBeValidationProblemAsync()).Select(error => (error.Field, error.Code))
            .Should().Equal(("redirectUri", ValidationErrorCodeDto.InvalidFormat));
    }

    [Test]
    public async Task Player_Connected_ShowsAndControlsThePlaybackAtSpotify()
    {
        await ConnectAsync();
        _factory.StreamingServices.OnJson(
            ApiUrl + "me/player",
            """
            {"is_playing": true, "progress_ms": 5000, "device": {"id": "dev1", "name": "Kitchen", "type": "Speaker",
              "is_active": true, "volume_percent": 40, "supports_volume": true},
             "item": {"id": "t1", "uri": "spotify:track:t1", "name": "Song", "duration_ms": 180000,
              "artists": [{"name": "K.Flay"}], "album": {"name": "Solutions",
              "images": [{"url": "https://i.scdn.co/image/abc", "width": 640}]}}}
            """);
        _factory.StreamingServices.On(
            url => url.AbsoluteUri.StartsWith(ApiUrl + "me/player/pause", StringComparison.Ordinal),
            _ => new HttpResponseMessage(HttpStatusCode.NoContent));

        SpotifyPlayerDto player = await _user.GetJsonAsync<SpotifyPlayerDto>("/api/v1/me/spotify/player");
        HttpResponseMessage pause = await _user.PostAsJsonAsync(
            "/api/v1/me/spotify/player/commands",
            new { type = "Pause" });

        player.IsPlaying.Should().BeTrue();
        player.PositionMilliseconds.Should().Be(5000);
        player.Track!.Name.Should().Be("Song");
        player.Track.DurationMilliseconds.Should().Be(180_000);
        player.Track.Image!.Url.Should().Be(new Uri("https://i.scdn.co/image/abc"));
        player.Device!.Name.Should().Be("Kitchen");
        pause.StatusCode.Should().Be(HttpStatusCode.NoContent);
        _factory.StreamingServices.Requests.Last().Url.AbsolutePath.Should().Be("/v1/me/player/pause");
        (await _other.GetAsync("/api/v1/me/spotify/player")).StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task SendSpotifyCommand_SpotifyRefuses_ReturnsTheCode()
    {
        await ConnectAsync();
        _factory.StreamingServices.OnJson(
            ApiUrl + "me/player/next",
            """{"error": {"status": 403, "message": "Premium required", "reason": "PREMIUM_REQUIRED"}}""",
            HttpStatusCode.Forbidden);
        _factory.StreamingServices.OnJson(
            ApiUrl + "me/player/previous",
            """{"error": {"status": 404, "reason": "NO_ACTIVE_DEVICE"}}""",
            HttpStatusCode.NotFound);
        _factory.StreamingServices.On(
            url => url.AbsoluteUri.StartsWith(ApiUrl + "me/player/play", StringComparison.Ordinal),
            _ =>
            {
                HttpResponseMessage response = new(HttpStatusCode.TooManyRequests);
                response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(
                    TimeSpan.FromSeconds(12));
                return response;
            });

        await (await Command(new { type = "Next" }))
            .ShouldBeProblemAsync(HttpStatusCode.Conflict, "streaming.premium_required");
        await (await Command(new { type = "Previous" }))
            .ShouldBeProblemAsync(HttpStatusCode.Conflict, "streaming.no_active_device");
        HttpResponseMessage limited = await Command(new { type = "Play" });
        await limited.ShouldBeProblemAsync(HttpStatusCode.ServiceUnavailable, "streaming.rate_limited");
        limited.Headers.RetryAfter!.Delta.Should().Be(TimeSpan.FromSeconds(12));
    }

    [Test]
    public async Task SendSpotifyCommand_MissingOrInvalidValues_IsRejectedWithoutAskingSpotify()
    {
        await ConnectAsync();
        _factory.StreamingServices.Reset();

        (await (await Command(new { type = "Seek" })).ShouldBeValidationProblemAsync())
            .Select(error => (error.Field, error.Code))
            .Should().Equal(("positionMilliseconds", ValidationErrorCodeDto.Required));
        (await (await Command(new { type = "Volume", volumePercent = 101 })).ShouldBeValidationProblemAsync())
            .Select(error => error.Field).Should().Equal("volumePercent");
        (await (await Command(new { type = "Transfer" })).ShouldBeValidationProblemAsync())
            .Select(error => error.Field).Should().Equal("deviceId");
        (await (await Command(new { type = "Play", trackUris = new[] { "spotify:track:ok", "https://x" } }))
                .ShouldBeValidationProblemAsync())
            .Select(error => error.Field).Should().Equal("trackUris");
        (await (await Command(new { type = "Play", contextUri = "spotify:user:me" }))
                .ShouldBeValidationProblemAsync())
            .Select(error => error.Field).Should().Equal("contextUri");
        (await Command(new { type = "Explode" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        _factory.StreamingServices.Requests.Should().BeEmpty();
    }

    [Test]
    public async Task ListSpotifyPlaylists_Connected_ReturnsAPageOfPlaylists()
    {
        await ConnectAsync();
        _factory.StreamingServices.OnJson(
            ApiUrl + "me/playlists",
            """
            {"offset": 0, "limit": 20, "total": 1, "items": [{"id": "p1", "uri": "spotify:playlist:p1",
              "name": "Road Trip", "owner": {"display_name": "Anna"}, "items": {"total": 12},
              "external_urls": {"spotify": "https://open.spotify.com/playlist/p1"}}]}
            """);
        _factory.StreamingServices.OnJson(
            ApiUrl + "playlists/p2/items",
            """{"error": {"status": 403, "message": "Forbidden"}}""",
            HttpStatusCode.Forbidden);

        PageDto<SpotifyPlaylistDto> page = await _user.GetJsonAsync<PageDto<SpotifyPlaylistDto>>(
            "/api/v1/me/spotify/playlists?limit=20");

        page.Items.Should().ContainSingle().Which.TrackCount.Should().Be(12);
        page.Total.Should().Be(1);
        _factory.StreamingServices.Requests.Last().Url.PathAndQuery
            .Should().Be("/v1/me/playlists?offset=0&limit=20");
        await (await _user.GetAsync("/api/v1/me/spotify/playlists/p2/tracks"))
            .ShouldBeProblemAsync(HttpStatusCode.Conflict, "streaming.restricted");
        (await (await _user.GetAsync("/api/v1/me/spotify/playlists?limit=51")).ShouldBeValidationProblemAsync())
            .Select(error => error.Field).Should().Equal("limit");
        (await (await _user.GetAsync("/api/v1/me/spotify/albums/a..b/tracks")).ShouldBeValidationProblemAsync())
            .Select(error => error.Field).Should().Equal("id");
    }

    [Test]
    public async Task DeleteMyServiceKey_Spotify_AlsoDisconnectsTheAccount()
    {
        await ConnectAsync();

        HttpResponseMessage response = await _user.DeleteAsync("/api/v1/me/service-keys/Spotify");

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        await using AsyncServiceScope scope = _factory.Services.CreateAsyncScope();
        (await scope.ServiceProvider.GetRequiredService<WaveMpDbContext>().StreamingConnections
            .AnyAsync(entry => entry.UserId == _userId)).Should().BeFalse();
        await (await _user.DeleteAsync("/api/v1/me/service-keys/Spotify"))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "key.not_set");
    }

    [Test]
    public async Task DisconnectSpotify_Connected_RemovesTheConnection()
    {
        await ConnectAsync();

        (await _user.DeleteAsync("/api/v1/me/spotify/connection")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        await (await _user.DeleteAsync("/api/v1/me/spotify/connection"))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "streaming.not_connected");
        (await _user.GetJsonAsync<StreamingServicesDto>("/api/v1/me/streaming-services")).Spotify.Status
            .Should().Be(SpotifyConnectionStatusDto.NotConnected);
    }

    [Test]
    public async Task GetAppleMusicDeveloperToken_KeyOfTheServer_IsSignedForEveryProfileAndNotCached()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        HttpResponseMessage saved = await _admin.PutAsJsonAsync(
            "/api/v1/service-keys/AppleMusic",
            new { teamId = "TEAM123456", keyId = "KEY1234567", privateKey = key.ExportPkcs8PrivateKeyPem() });
        saved.StatusCode.Should().Be(HttpStatusCode.OK, await saved.Content.ReadAsStringAsync());
        (await saved.Content.ReadAsStringAsync()).Should().NotContain("PRIVATE KEY");

        HttpResponseMessage response = await _user.GetAsync("/api/v1/me/apple-music/developer-token");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        AppleMusicDeveloperTokenDto token = (await response.Content.ReadFromJsonAsync<AppleMusicDeveloperTokenDto>(
            HttpClientExtensions.JsonOptions))!;
        token.Token.Split('.').Should().HaveCount(3);
        token.ExpiresAt.Should().BeAfter(DateTimeOffset.UtcNow.AddHours(11));
        (await _user.GetJsonAsync<StreamingServicesDto>("/api/v1/me/streaming-services")).AppleMusic.Available
            .Should().BeTrue();
    }

    [Test]
    public async Task SaveServiceKey_AppleMusicKeyThatIsNoPem_IsRejected()
    {
        HttpResponseMessage response = await _admin.PutAsJsonAsync(
            "/api/v1/service-keys/AppleMusic",
            new { teamId = "TEAM123456", keyId = "KEY1234567", privateKey = "not a key" });

        (await response.ShouldBeValidationProblemAsync()).Select(error => (error.Field, error.Code))
            .Should().Equal(("privateKey", ValidationErrorCodeDto.InvalidFormat));
    }

    private Task<HttpResponseMessage> Command(object command)
    {
        return _user.PostAsJsonAsync("/api/v1/me/spotify/player/commands", command);
    }

    private async Task SaveAppAsync()
    {
        HttpResponseMessage response = await _user.PutAsJsonAsync(
            "/api/v1/me/service-keys/Spotify",
            new { clientId = ClientId, clientSecret = ClientSecret });
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private void AnswerTokens()
    {
        _factory.StreamingServices.OnJson(
            TokenUrl,
            """{"access_token": "access-token", "expires_in": 3600, "refresh_token": "refresh-token"}""");
    }

    private async Task ConnectAsync()
    {
        await SaveAppAsync();
        SpotifyAuthorizationDto authorization = await _user.GetJsonAsync<SpotifyAuthorizationDto>(
            "/api/v1/me/spotify/authorization?redirectUri=" + Uri.EscapeDataString(RedirectUri));
        AnswerTokens();
        _factory.StreamingServices.OnJson(ApiUrl + "me", """{"id": "anna", "product": "premium"}""");
        HttpResponseMessage response = await _user.PutAsJsonAsync(
            "/api/v1/me/spotify/connection",
            new { code = "code", state = HttpUtility.ParseQueryString(authorization.Url.Query)["state"] });
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }
}
