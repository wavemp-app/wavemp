using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using Microsoft.AspNetCore.Http;
using WaveMP.Service.Dtos;
using WaveMP.Service.Tests.IntegrationTests.Extensions;

namespace WaveMP.Service.Tests.IntegrationTests;

/// <summary>
/// The personal API keys through the API: creating, listing and revoking them with a session, and requests with a key
/// in the header X-API-Key, limited to the permissions of the key.
/// </summary>
[TestFixture]
[Category("Integration")]
public class ApiKeysApiTests
{
    private const string MyPath = "/api/v1/me/api-keys";
    private const string AdminPath = "/api/v1/api-keys";
    private const string HeaderName = "X-API-Key";

    /// <summary>
    /// The reverse proxy the service trusts in these tests; its requests name their client in X-Forwarded-For.
    /// </summary>
    private static readonly IPAddress _trustedProxy = IPAddress.Parse("192.0.2.10");

    private WaveMpWebApplicationFactory _factory = null!;
    private HttpClient _admin = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        _factory = new WaveMpWebApplicationFactory(
            "wavemp_tests_service_api_keys",
            freshDatabase: true,
            settings: new Dictionary<string, string?> { ["ReverseProxy:TrustedProxies"] = _trustedProxy.ToString() });
        _admin = await _factory.CreateAdminClientAsync();
    }

    [OneTimeTearDown]
    public async Task OneTimeTearDown()
    {
        _admin?.Dispose();
        await _factory.DeleteDatabaseAsync();
        await _factory.DisposeAsync();
    }

    [Test]
    public async Task CreateMyApiKey_ReturnsTheKeyOnceAndListsOnlyItsPrefix()
    {
        HttpResponseMessage response = await _admin.PostAsJsonAsync(
            MyPath,
            new { name = "  n8n  ", permissions = new[] { "Admin", "ReadLibrary" } },
            HttpClientExtensions.JsonOptions);

        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        CreatedApiKeyDto created = (await response.Content.ReadFromJsonAsync<CreatedApiKeyDto>(
            HttpClientExtensions.JsonOptions))!;
        response.Headers.Location!.AbsolutePath.Should().Be($"{MyPath}/{created.ApiKey.Id}");
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        created.Key.Should().StartWith("wmp_").And.HaveLength(44);
        created.ApiKey.Name.Should().Be("n8n");
        created.ApiKey.Prefix.Should().Be(created.Key[..12]);
        created.ApiKey.Permissions.Should().Equal(ApiKeyPermissionDto.ReadLibrary, ApiKeyPermissionDto.Admin);
        created.ApiKey.LastUsedAt.Should().BeNull();

        string list = await _admin.GetStringAsync(MyPath);
        list.Should().Contain(created.ApiKey.Prefix).And.NotContain(created.Key);
        ApiKeyDto single = await _admin.GetJsonAsync<ApiKeyDto>($"{MyPath}/{created.ApiKey.Id}");
        single.Id.Should().Be(created.ApiKey.Id);
    }

    [Test]
    public async Task Requests_WithKey_AreLimitedToItsPermissions()
    {
        CreatedApiKeyDto reader = await CreateKeyAsync(_admin, "Reader", "ReadLibrary");
        using HttpClient client = CreateKeyClient(reader.Key);

        HttpResponseMessage tracks = await client.GetAsync("/api/v1/tracks");
        HttpResponseMessage playlist = await client.PostAsJsonAsync(
            "/api/v1/me/playlists",
            new { name = "Not allowed" },
            HttpClientExtensions.JsonOptions);
        HttpResponseMessage users = await client.GetAsync("/api/v1/users");
        HttpResponseMessage playback = await client.GetAsync("/api/v1/me/playback-state");

        tracks.StatusCode.Should().Be(HttpStatusCode.OK, await tracks.Content.ReadAsStringAsync());
        await playlist.ShouldBeProblemAsync(HttpStatusCode.Forbidden, "auth.forbidden");
        await users.ShouldBeProblemAsync(HttpStatusCode.Forbidden, "auth.forbidden");
        await playback.ShouldBeProblemAsync(HttpStatusCode.Forbidden, "auth.forbidden");
    }

    /// <summary>
    /// The playlists of the connected streaming accounts come from another account of the user: a key lists them for
    /// an import only with ManageCollection, like it previews and imports them, not with ReadLibrary alone.
    /// </summary>
    [TestCase("/api/v1/me/spotify/import-playlists")]
    [TestCase("/api/v1/me/apple-music/import-playlists")]
    [TestCase("/api/v1/me/youtube/import-playlists")]
    public async Task ServicePlaylistLists_WithKey_NeedManageCollection(string path)
    {
        CreatedApiKeyDto reader = await CreateKeyAsync(_admin, "Reader", "ReadLibrary");
        CreatedApiKeyDto collector = await CreateKeyAsync(_admin, "Collector", "ManageCollection");
        using HttpClient readerClient = CreateKeyClient(reader.Key);
        using HttpClient collectorClient = CreateKeyClient(collector.Key);

        HttpResponseMessage denied = await readerClient.GetAsync(path);
        HttpResponseMessage allowed = await collectorClient.GetAsync(path);

        await denied.ShouldBeProblemAsync(HttpStatusCode.Forbidden, "auth.forbidden");
        // The profile has no account of the service: the answer comes from the endpoint, not from the key check.
        allowed.StatusCode.Should().NotBe(HttpStatusCode.Forbidden, await allowed.Content.ReadAsStringAsync());
        allowed.StatusCode.Should().NotBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task MediaRequests_WithKey_NeedReadLibrary()
    {
        CreatedApiKeyDto reader = await CreateKeyAsync(_admin, "Media reader", "ReadLibrary");
        CreatedApiKeyDto remote = await CreateKeyAsync(_admin, "Media remote", "ControlPlayback");
        using HttpClient readerClient = CreateKeyClient(reader.Key);
        using HttpClient remoteClient = CreateKeyClient(remote.Key);
        string path = $"/api/v1/tracks/{Guid.NewGuid()}/cover";

        HttpResponseMessage allowed = await readerClient.GetAsync(path);
        HttpResponseMessage denied = await remoteClient.GetAsync(path);

        // The key passes the authorization; the song does not exist.
        await allowed.ShouldBeProblemAsync(HttpStatusCode.NotFound, "track.not_found");
        await denied.ShouldBeProblemAsync(HttpStatusCode.Forbidden, "auth.forbidden");
    }

    [Test]
    public async Task Requests_WithAdminKey_ReachTheAdministration()
    {
        CreatedApiKeyDto key = await CreateKeyAsync(_admin, "Admin tool", "Admin");
        using HttpClient client = CreateKeyClient(key.Key);

        HttpResponseMessage users = await client.GetAsync("/api/v1/users");

        users.StatusCode.Should().Be(HttpStatusCode.OK, await users.Content.ReadAsStringAsync());
    }

    [Test]
    public async Task Requests_WithControlPlaybackKey_GetTicketsOfTheRealTimeConnection()
    {
        CreatedApiKeyDto player = await CreateKeyAsync(_admin, "Player", "ControlPlayback");
        CreatedApiKeyDto reader = await CreateKeyAsync(_admin, "Reader", "ReadLibrary");
        using HttpClient playerClient = CreateKeyClient(player.Key);
        using HttpClient readerClient = CreateKeyClient(reader.Key);

        HttpResponseMessage allowed = await playerClient.PostAsync("/api/v1/me/device-hub-tickets", null);
        HttpResponseMessage denied = await readerClient.PostAsync("/api/v1/me/device-hub-tickets", null);

        allowed.StatusCode.Should().Be(HttpStatusCode.OK, await allowed.Content.ReadAsStringAsync());
        await denied.ShouldBeProblemAsync(HttpStatusCode.Forbidden, "auth.forbidden");
        DeviceHubTicketDto ticket = (await allowed.Content.ReadFromJsonAsync<DeviceHubTicketDto>(
            HttpClientExtensions.JsonOptions))!;
        await using var hub = DeviceHubClient.Create(
            _factory.Server,
            () => Task.FromResult<string?>(ticket.Ticket));
        await hub.StartAsync();
        RegisterResultDto registered = await hub.RegisterAsync("automation");
        registered.Status.Should().Be(RegisterStatusDto.Registered);

        await _admin.DeleteAsync($"{MyPath}/{player.ApiKey.Id}");

        (await hub.Closed.WaitAsync(TimeSpan.FromSeconds(10))).Should().BeNull();
    }

    [Test]
    public async Task Requests_WithKey_CannotManageKeysOrSessions()
    {
        CreatedApiKeyDto key = await CreateKeyAsync(
            _admin,
            "Everything",
            "ReadLibrary",
            "ControlPlayback",
            "ManageCollection",
            "Upload",
            "Admin");
        using HttpClient client = CreateKeyClient(key.Key);

        HttpResponseMessage list = await client.GetAsync(MyPath);
        HttpResponseMessage create = await client.PostAsJsonAsync(
            MyPath,
            new { name = "Another", permissions = new[] { "ReadLibrary" } },
            HttpClientExtensions.JsonOptions);
        HttpResponseMessage all = await client.GetAsync(AdminPath);
        HttpResponseMessage session = await client.GetAsync("/api/v1/sessions/current");
        HttpResponseMessage pin = await client.DeleteAsync("/api/v1/me/pin");

        await list.ShouldBeProblemAsync(HttpStatusCode.Forbidden, "auth.forbidden");
        await create.ShouldBeProblemAsync(HttpStatusCode.Forbidden, "auth.forbidden");
        await all.ShouldBeProblemAsync(HttpStatusCode.Forbidden, "auth.forbidden");
        await session.ShouldBeProblemAsync(HttpStatusCode.Forbidden, "auth.forbidden");
        await pin.ShouldBeProblemAsync(HttpStatusCode.Forbidden, "auth.forbidden");
    }

    /// <summary>
    /// A key of the administration cannot remove the PIN of a profile or create, promote or delete profiles: with the
    /// profile selection, which needs nothing but the PIN, that would give the tool a session of any profile and with
    /// it keys of every permission.
    /// </summary>
    [Test]
    public async Task Requests_WithAdminKey_CannotManageProfilesOrTheirPins()
    {
        CreatedApiKeyDto key = await CreateKeyAsync(_admin, "Admin tool", "ReadLibrary", "Admin");
        using HttpClient client = CreateKeyClient(key.Key);
        UserDto user = await _admin.CreateUserAsync(new { name = $"Protected {HttpClientExtensions.Unique()}" });
        using HttpClient anonymous = _factory.CreateClient();
        using HttpClient userClient = _factory.CreateAuthorizedClient(
            (await anonymous.CreateSessionAsync(user.Id)).Token);
        (await userClient.PutAsJsonAsync("/api/v1/me/pin", new { pin = "4711" })).StatusCode
            .Should().Be(HttpStatusCode.OK);

        HttpResponseMessage resetPin = await client.DeleteAsync($"/api/v1/users/{user.Id}/pin");
        HttpResponseMessage create = await client.PostAsJsonAsync(
            "/api/v1/users",
            new { name = $"Created by a key {HttpClientExtensions.Unique()}", role = "Admin" },
            HttpClientExtensions.JsonOptions);
        HttpResponseMessage promote = await client.PatchAsJsonAsync(
            $"/api/v1/users/{user.Id}",
            new { role = "Admin" },
            HttpClientExtensions.JsonOptions);
        HttpResponseMessage delete = await client.DeleteAsync($"/api/v1/users/{user.Id}");
        HttpResponseMessage list = await client.GetAsync("/api/v1/users");

        await resetPin.ShouldBeProblemAsync(HttpStatusCode.Forbidden, "auth.forbidden");
        await create.ShouldBeProblemAsync(HttpStatusCode.Forbidden, "auth.forbidden");
        await promote.ShouldBeProblemAsync(HttpStatusCode.Forbidden, "auth.forbidden");
        await delete.ShouldBeProblemAsync(HttpStatusCode.Forbidden, "auth.forbidden");
        list.StatusCode.Should().Be(HttpStatusCode.OK);
        HttpResponseMessage selection = await anonymous.PostAsJsonAsync(
            "/api/v1/sessions",
            new { profileId = user.Id },
            HttpClientExtensions.JsonOptions);
        await selection.ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "profile.pin_required");
        UserDto unchanged = await _admin.GetJsonAsync<UserDto>($"/api/v1/users/{user.Id}");
        unchanged.Role.Should().Be(RoleDto.User);
    }

    /// <summary>
    /// A key cannot connect, replace or remove the accounts of other services of the profile, nor fetch the token of
    /// the server for Apple Music or let the server load pictures from addresses.
    /// </summary>
    [TestCase("PUT", "/api/v1/me/scrobbling/LastFm")]
    [TestCase("DELETE", "/api/v1/me/scrobbling/LastFm")]
    [TestCase("PUT", "/api/v1/me/service-keys/Spotify")]
    [TestCase("DELETE", "/api/v1/me/service-keys/Spotify")]
    [TestCase("GET", "/api/v1/me/spotify/authorization")]
    [TestCase("PUT", "/api/v1/me/spotify/connection")]
    [TestCase("DELETE", "/api/v1/me/spotify/connection")]
    [TestCase("GET", "/api/v1/me/youtube/authorization")]
    [TestCase("PUT", "/api/v1/me/youtube/connection")]
    [TestCase("DELETE", "/api/v1/me/youtube/connection")]
    [TestCase("GET", "/api/v1/me/apple-music/developer-token")]
    [TestCase("DELETE", "/api/v1/me/media-servers/Plex")]
    [TestCase("POST", "/api/v1/image-downloads")]
    public async Task Requests_WithKeyOfEveryPermission_CannotChangeTheAccountsOfOtherServices(
        string method,
        string path)
    {
        CreatedApiKeyDto key = await CreateKeyAsync(
            _admin,
            "Everything",
            "ReadLibrary",
            "ControlPlayback",
            "ManageCollection",
            "Upload",
            "Admin");
        using HttpClient client = CreateKeyClient(key.Key);

        HttpResponseMessage response = await client.SendJsonAsync(method, path, "{}");

        await response.ShouldBeProblemAsync(HttpStatusCode.Forbidden, "auth.forbidden");
    }

    [Test]
    public async Task Requests_WithRevokedKey_AreUnauthorized()
    {
        CreatedApiKeyDto key = await CreateKeyAsync(_admin, "Short-lived", "ReadLibrary");
        using HttpClient client = CreateKeyClient(key.Key);
        (await client.GetAsync("/api/v1/tracks")).StatusCode.Should().Be(HttpStatusCode.OK);

        HttpResponseMessage revoked = await _admin.DeleteAsync($"{MyPath}/{key.ApiKey.Id}");
        HttpResponseMessage again = await _admin.DeleteAsync($"{MyPath}/{key.ApiKey.Id}");
        HttpResponseMessage after = await client.GetAsync("/api/v1/tracks");

        revoked.StatusCode.Should().Be(HttpStatusCode.NoContent);
        await again.ShouldBeProblemAsync(HttpStatusCode.NotFound, "apikey.not_found");
        await after.ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "auth.unauthorized");
    }

    [TestCase("not-a-key")]
    [TestCase("wmp_AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    public async Task Requests_WithUnknownKey_AreUnauthorized(string key)
    {
        using HttpClient client = CreateKeyClient(key);

        HttpResponseMessage response = await client.GetAsync("/api/v1/tracks");

        await response.ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "auth.unauthorized");
    }

    [Test]
    public async Task Requests_WithTooManyWrongKeysFromOneAddress_AreRefusedForTheMinuteAndLogged()
    {
        CreatedApiKeyDto valid = await CreateKeyAsync(_admin, "Valid", "ReadLibrary");
        var guesser = IPAddress.Parse("203.0.113.7");
        var other = IPAddress.Parse("203.0.113.8");

        for (int attempt = 1; attempt <= 20; attempt++)
        {
            HttpContext wrong = await SendWithKeyAsync(guesser, $"wmp_{attempt:D40}");
            wrong.Response.StatusCode.Should().Be(StatusCodes.Status401Unauthorized, "attempt {0}", attempt);
        }

        HttpContext limited = await SendWithKeyAsync(guesser, "wmp_" + new string('B', 40));
        HttpContext validFromThere = await SendWithKeyAsync(guesser, valid.Key);
        HttpContext validElsewhere = await SendWithKeyAsync(other, valid.Key);

        limited.Response.StatusCode.Should().Be(StatusCodes.Status429TooManyRequests);
        int.Parse(limited.Response.Headers.RetryAfter.ToString(), CultureInfo.InvariantCulture)
            .Should().BeInRange(1, 60);
        using StreamReader reader = new(limited.Response.Body);
        JsonNode problem = JsonNode.Parse(await reader.ReadToEndAsync())!;
        problem["code"]!.GetValue<string>().Should().Be("apikey.too_many_failures");
        problem["status"]!.GetValue<int>().Should().Be(StatusCodes.Status429TooManyRequests);
        validFromThere.Response.StatusCode.Should().Be(StatusCodes.Status429TooManyRequests);
        validElsewhere.Response.StatusCode.Should().Be(StatusCodes.Status200OK);
        _factory.Log.Entries.Should().Contain(entry =>
            entry.StartsWith("Warning WaveMP.Service.ApiKeys", StringComparison.Ordinal)
            && entry.Contains("203.0.113.7", StringComparison.Ordinal));
    }

    [Test]
    public async Task Requests_WithTooManyWrongKeysFromOneAddress_StillLetThroughAKeyThatWorkedBefore()
    {
        CreatedApiKeyDto neighbour = await CreateKeyAsync(_admin, "Neighbour", "ReadLibrary");
        CreatedApiKeyDto unused = await CreateKeyAsync(_admin, "Not used yet", "ReadLibrary");
        var shared = IPAddress.Parse("203.0.113.40");
        HttpContext before = await SendWithKeyAsync(shared, neighbour.Key);

        for (int attempt = 1; attempt <= 20; attempt++)
        {
            HttpContext wrong = await SendWithKeyAsync(shared, $"wmp_{attempt:D40}");
            wrong.Response.StatusCode.Should().Be(StatusCodes.Status401Unauthorized, "attempt {0}", attempt);
        }

        HttpContext neighbourDuring = await SendWithKeyAsync(shared, neighbour.Key);
        HttpContext unusedDuring = await SendWithKeyAsync(shared, unused.Key);
        (await _admin.DeleteAsync($"{MyPath}/{neighbour.ApiKey.Id}")).StatusCode
            .Should().Be(HttpStatusCode.NoContent);
        HttpContext revoked = await SendWithKeyAsync(shared, neighbour.Key);
        HttpContext revokedAgain = await SendWithKeyAsync(shared, neighbour.Key);

        before.Response.StatusCode.Should().Be(StatusCodes.Status200OK);
        neighbourDuring.Response.StatusCode.Should().Be(StatusCodes.Status200OK);
        unusedDuring.Response.StatusCode.Should().Be(StatusCodes.Status429TooManyRequests);
        // A revoked key costs one lookup in the database and is then refused like any other.
        revoked.Response.StatusCode.Should().Be(StatusCodes.Status401Unauthorized);
        revokedAgain.Response.StatusCode.Should().Be(StatusCodes.Status429TooManyRequests);
    }

    [Test]
    public async Task Requests_WithTooManyWrongKeysBehindATrustedProxy_LimitOnlyTheClientThatSentThem()
    {
        CreatedApiKeyDto valid = await CreateKeyAsync(_admin, "Behind the proxy", "ReadLibrary");
        const string Guesser = "203.0.113.20";

        for (int attempt = 1; attempt <= 20; attempt++)
        {
            HttpContext wrong = await SendWithKeyAsync(_trustedProxy, $"wmp_{attempt:D40}", forwardedFor: Guesser);
            wrong.Response.StatusCode.Should().Be(StatusCodes.Status401Unauthorized, "attempt {0}", attempt);
        }

        HttpContext limited = await SendWithKeyAsync(_trustedProxy, valid.Key, forwardedFor: Guesser);
        HttpContext otherClient = await SendWithKeyAsync(_trustedProxy, valid.Key, forwardedFor: "203.0.113.21");
        HttpContext chain = await SendWithKeyAsync(
            _trustedProxy,
            valid.Key,
            forwardedFor: $"{Guesser}, 203.0.113.22");

        limited.Response.StatusCode.Should().Be(StatusCodes.Status429TooManyRequests);
        otherClient.Response.StatusCode.Should().Be(StatusCodes.Status200OK);
        // The proxy appends the address it got the request from; what the client wrote before it is not taken over.
        chain.Response.StatusCode.Should().Be(StatusCodes.Status200OK);
        _factory.Log.Entries.Should().Contain(entry =>
            entry.StartsWith("Warning WaveMP.Service.ApiKeys", StringComparison.Ordinal)
            && entry.Contains(Guesser, StringComparison.Ordinal));
    }

    [Test]
    public async Task Requests_WithForwardedForFromAnUntrustedAddress_CountAsThatAddressAndAreLogged()
    {
        CreatedApiKeyDto valid = await CreateKeyAsync(_admin, "Not behind the proxy", "ReadLibrary");
        var untrusted = IPAddress.Parse("203.0.113.30");

        for (int attempt = 1; attempt <= 20; attempt++)
        {
            HttpContext wrong = await SendWithKeyAsync(
                untrusted,
                $"wmp_{attempt:D40}",
                forwardedFor: $"203.0.113.{100 + attempt}");
            wrong.Response.StatusCode.Should().Be(StatusCodes.Status401Unauthorized, "attempt {0}", attempt);
        }

        HttpContext limited = await SendWithKeyAsync(untrusted, valid.Key, forwardedFor: "203.0.113.31");

        limited.Response.StatusCode.Should().Be(StatusCodes.Status429TooManyRequests);
        _factory.Log.Entries.Should().ContainSingle(entry =>
            entry.StartsWith("Warning WaveMP.Service.Proxies", StringComparison.Ordinal))
            .Which.Should().Contain("203.0.113.30").And.Contain("ReverseProxy__TrustedProxies");
    }

    [Test]
    public async Task Requests_WithKey_RecordTheLastUse()
    {
        CreatedApiKeyDto key = await CreateKeyAsync(_admin, "Used", "ReadLibrary");
        using HttpClient client = CreateKeyClient(key.Key);

        (await client.GetAsync("/api/v1/tracks")).StatusCode.Should().Be(HttpStatusCode.OK);

        ApiKeyDto used = await _admin.GetJsonAsync<ApiKeyDto>($"{MyPath}/{key.ApiKey.Id}");
        used.LastUsedAt.Should().BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(1));
    }

    [Test]
    public async Task CreateMyApiKey_PermissionTheProfileMayNotGrant_IsRejected()
    {
        using HttpClient listener = await CreateProfileClientAsync(canImportFiles: false);

        HttpResponseMessage admin = await listener.PostAsJsonAsync(
            MyPath,
            new { name = "Tool", permissions = new[] { "Admin" } },
            HttpClientExtensions.JsonOptions);
        HttpResponseMessage upload = await listener.PostAsJsonAsync(
            MyPath,
            new { name = "Tool", permissions = new[] { "Upload" } },
            HttpClientExtensions.JsonOptions);
        ApiKeyPermissionsDto grantable = await listener.GetJsonAsync<ApiKeyPermissionsDto>($"{MyPath}/permissions");

        (await admin.ShouldBeValidationProblemAsync()).Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new { Field = "permissions", Code = ValidationErrorCodeDto.InvalidValue });
        (await upload.ShouldBeValidationProblemAsync()).Should().ContainSingle()
            .Which.Field.Should().Be("permissions");
        grantable.Permissions.Should().Equal(
            ApiKeyPermissionDto.ReadLibrary,
            ApiKeyPermissionDto.ControlPlayback,
            ApiKeyPermissionDto.ManageCollection);
    }

    [TestCase("{\"name\":\"Tool\",\"permissions\":[]}", "permissions", ValidationErrorCodeDto.MinItems)]
    [TestCase("{\"name\":\"Tool\"}", "permissions", ValidationErrorCodeDto.Required)]
    [TestCase(
        "{\"name\":\"Tool\",\"permissions\":[\"ReadLibrary\",\"ReadLibrary\"]}",
        "permissions",
        ValidationErrorCodeDto.Duplicate)]
    [TestCase(
        "{\"name\":\"Tool\",\"permissions\":[\"ReadLibrary\",\"ReadLibrary\",\"ReadLibrary\",\"ReadLibrary\","
            + "\"ReadLibrary\",\"ReadLibrary\"]}",
        "permissions",
        ValidationErrorCodeDto.MaxItems)]
    [TestCase("{\"name\":\"   \",\"permissions\":[\"ReadLibrary\"]}", "name", ValidationErrorCodeDto.Required)]
    [TestCase(
        "{\"name\":\"Tab\\tName\",\"permissions\":[\"ReadLibrary\"]}",
        "name",
        ValidationErrorCodeDto.InvalidFormat)]
    public async Task CreateMyApiKey_InvalidRequest_ReturnsTheCodeOfTheField(
        string body,
        string field,
        ValidationErrorCodeDto code)
    {
        HttpResponseMessage response = await _admin.SendJsonAsync("POST", MyPath, body);

        IReadOnlyList<ValidationErrorDto> errors = await response.ShouldBeValidationProblemAsync();
        errors.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Field = field, Code = code });
    }

    [Test]
    public async Task CreateMyApiKey_UnknownPermission_ReturnsBadRequest()
    {
        HttpResponseMessage response = await _admin.SendJsonAsync(
            "POST",
            MyPath,
            "{\"name\":\"Tool\",\"permissions\":[\"Everything\"]}");

        await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "request.invalid");
    }

    [Test]
    public async Task CreateMyApiKey_FiftyKeys_RejectsTheNext()
    {
        using HttpClient listener = await CreateProfileClientAsync(canImportFiles: false);
        for (int index = 0; index < 50; index++)
        {
            await CreateKeyAsync(listener, $"Key {index}", "ReadLibrary");
        }

        HttpResponseMessage response = await listener.PostAsJsonAsync(
            MyPath,
            new { name = "One too many", permissions = new[] { "ReadLibrary" } },
            HttpClientExtensions.JsonOptions);

        await response.ShouldBeProblemAsync(HttpStatusCode.Conflict, "apikey.limit_reached");
        (await listener.GetJsonAsync<PageDto<ApiKeyDto>>($"{MyPath}?limit=1")).Total.Should().Be(50);
    }

    [Test]
    public async Task ApiKeys_OfAllProfiles_TheAdminSeesAndRevokes()
    {
        using HttpClient listener = await CreateProfileClientAsync(canImportFiles: true);
        CreatedApiKeyDto key = await CreateKeyAsync(listener, "Uploader", "Upload");
        using HttpClient keyClient = CreateKeyClient(key.Key);
        (await keyClient.GetAsync("/api/v1/imports")).StatusCode.Should().Be(HttpStatusCode.OK);

        PageDto<ApiKeyDto> all = await _admin.GetJsonAsync<PageDto<ApiKeyDto>>($"{AdminPath}?limit=100");
        HttpResponseMessage listenerList = await listener.GetAsync(AdminPath);
        HttpResponseMessage otherProfile = await _admin.DeleteAsync($"{MyPath}/{key.ApiKey.Id}");
        HttpResponseMessage revoked = await _admin.DeleteAsync($"{AdminPath}/{key.ApiKey.Id}");

        all.Items.Should().ContainSingle(item => item.Id == key.ApiKey.Id)
            .Which.Profile.Id.Should().Be(key.ApiKey.Profile.Id);
        await listenerList.ShouldBeProblemAsync(HttpStatusCode.Forbidden, "auth.forbidden");
        await otherProfile.ShouldBeProblemAsync(HttpStatusCode.NotFound, "apikey.not_found");
        revoked.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await keyClient.GetAsync("/api/v1/imports")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task ApiKeys_OfAProfileThatLosesTheAdminRole_LoseTheAdministration()
    {
        UserDto user = await _admin.CreateUserAsync(
            new { name = $"Second admin {HttpClientExtensions.Unique()}", role = "Admin" });
        using HttpClient anonymous = _factory.CreateClient();
        CreatedSessionDto session = await anonymous.CreateSessionAsync(user.Id);
        using HttpClient userClient = _factory.CreateAuthorizedClient(session.Token);
        CreatedApiKeyDto key = await CreateKeyAsync(userClient, "Admin tool", "ReadLibrary", "Admin");
        using HttpClient keyClient = CreateKeyClient(key.Key);
        (await keyClient.GetAsync("/api/v1/users")).StatusCode.Should().Be(HttpStatusCode.OK);

        HttpResponseMessage demoted = await _admin.PatchAsJsonAsync(
            $"/api/v1/users/{user.Id}",
            new { role = "User" },
            HttpClientExtensions.JsonOptions);

        demoted.StatusCode.Should().Be(HttpStatusCode.OK);
        await (await keyClient.GetAsync("/api/v1/users")).ShouldBeProblemAsync(
            HttpStatusCode.Forbidden,
            "auth.forbidden");
        (await keyClient.GetAsync("/api/v1/tracks")).StatusCode.Should().Be(HttpStatusCode.OK);
        ApiKeyDto listed = await userClient.GetJsonAsync<ApiKeyDto>($"{MyPath}/{key.ApiKey.Id}");
        listed.Permissions.Should().Equal(ApiKeyPermissionDto.ReadLibrary);
    }

    [Test]
    public async Task OpenApi_DescribesTheKeyAsSecuritySchemeWithThePermissionOfEachOperation()
    {
        using HttpClient anonymous = _factory.CreateClient();
        JsonNode document = JsonNode.Parse(await anonymous.GetStringAsync("/openapi/v1.json"))!;

        JsonNode scheme = document["components"]!["securitySchemes"]!["ApiKey"]!;
        scheme["type"]!.GetValue<string>().Should().Be("apiKey");
        scheme["in"]!.GetValue<string>().Should().Be("header");
        scheme["name"]!.GetValue<string>().Should().Be(HeaderName);
        JsonArray tracks = document["paths"]!["/api/v1/tracks"]!["get"]!["security"]!.AsArray();
        tracks.Select(requirement => requirement!["ApiKey"]?[0]?.GetValue<string>())
            .Should().Contain("ReadLibrary");
        JsonArray keys = document["paths"]![MyPath]!["get"]!["security"]!.AsArray();
        keys.Should().OnlyContain(requirement => requirement!["ApiKey"] == null);
    }

    private HttpClient CreateKeyClient(string key)
    {
        HttpClient client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add(HeaderName, key);
        return client;
    }

    private async Task<HttpClient> CreateProfileClientAsync(bool canImportFiles)
    {
        UserDto user = await _admin.CreateUserAsync(new
        {
            name = $"Listener {HttpClientExtensions.Unique()}",
            canImportFiles,
        });
        using HttpClient anonymous = _factory.CreateClient();
        CreatedSessionDto session = await anonymous.CreateSessionAsync(user.Id);
        return _factory.CreateAuthorizedClient(session.Token);
    }

    /// <summary>
    /// A request with the key from the client address, which the other tests do not use, so their wrong keys and the
    /// ones of this request are counted apart; with <paramref name="forwardedFor"/> as the header X-Forwarded-For.
    /// </summary>
    private Task<HttpContext> SendWithKeyAsync(IPAddress client, string key, string? forwardedFor = null)
    {
        return _factory.Server.SendAsync(context =>
        {
            context.Request.Method = HttpMethods.Get;
            context.Request.Path = "/api/v1/tracks";
            context.Request.Headers[HeaderName] = key;
            if (forwardedFor is not null)
            {
                context.Request.Headers["X-Forwarded-For"] = forwardedFor;
            }

            context.Connection.RemoteIpAddress = client;
        });
    }

    private static async Task<CreatedApiKeyDto> CreateKeyAsync(
        HttpClient client,
        string name,
        params string[] permissions)
    {
        HttpResponseMessage response = await client.PostAsJsonAsync(
            MyPath,
            new { name, permissions },
            HttpClientExtensions.JsonOptions);
        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<CreatedApiKeyDto>(HttpClientExtensions.JsonOptions))!;
    }
}
