using System.Net;
using System.Net.Http.Json;
using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using WaveMP.Core.Scrobbling.Clients;
using WaveMP.Data;
using WaveMP.Data.Entities;
using WaveMP.Service.Dtos;
using WaveMP.Service.Tests.IntegrationTests.Extensions;

namespace WaveMP.Service.Tests.IntegrationTests;

/// <summary>
/// The settings of services of the server through the API: keys are write-only, stored encrypted and tested against
/// simulated services (fanart.tv through the simulated web, Last.fm through NSubstitute). No request leaves the
/// process.
/// </summary>
[TestFixture]
[Category("Integration")]
public class ServiceKeysApiTests
{
    private const string Path = "/api/v1/service-keys";
    private const string FanartTvKey = "0123456789abcdefFEDCBA9876543210";
    private const string LastFmKey = "a1b2c3d4e5f6a7b8c9d0a1b2c3d4e5f6";
    private const string LastFmSecret = "f6e5d4c3b2a1f6e5d4c3b2a1f6e5d4c3";
    private const string DatabaseName = "wavemp_tests_service_service_keys";
    private const string EnvironmentDatabaseName = "wavemp_tests_service_service_keys_environment";
    private const string UpgradeDatabaseName = "wavemp_tests_service_service_keys_upgrade";
    private const string FanartTvAddress = "https://webservice.fanart.tv/v3/music/";

    private WaveMpWebApplicationFactory _factory = null!;
    private HttpClient _anonymous = null!;
    private HttpClient _admin = null!;
    private HttpClient _user = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        _factory = new WaveMpWebApplicationFactory(
            DatabaseName,
            freshDatabase: true,
            settings: NoLastFmVariables());
        _anonymous = _factory.CreateClient();
        _admin = await _factory.CreateAdminClientAsync();
        UserDto user = await _admin.CreateUserAsync(new { name = $"Listener {HttpClientExtensions.Unique()}" });
        CreatedSessionDto session = await _anonymous.CreateSessionAsync(user.Id);
        _user = _factory.CreateAuthorizedClient(session.Token);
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
        await _admin.DeleteAsync($"{Path}/LastFm");
        await _admin.DeleteAsync($"{Path}/FanartTv");
        await _admin.DeleteAsync($"{Path}/AcoustId");
        await _admin.DeleteAsync($"{Path}/Discogs");
        _factory.ArtistLookups.Reset();
        _factory.LastFm.ClearReceivedCalls();
    }

    [Test]
    public async Task GetServiceKeys_NewInstallation_ListsTheServicesWithoutKeys()
    {
        ServiceKeysDto keys = await _admin.GetJsonAsync<ServiceKeysDto>(Path);

        keys.Services.Select(service => service.Service)
            .Should().Equal(
                ExternalServiceDto.LastFm,
                ExternalServiceDto.FanartTv,
                ExternalServiceDto.AcoustId,
                ExternalServiceDto.Discogs,
                ExternalServiceDto.AppleMusic,
                ExternalServiceDto.YouTube);
        keys.Services.Should().AllSatisfy(service =>
        {
            service.Status.Should().Be(ServiceKeyStatusDto.NotSet);
            service.Source.Should().Be(ServiceKeySourceDto.None);
            service.Fields.Should().AllSatisfy(field => field.IsSet.Should().BeFalse());
        });
        keys.Services[0].Fields.Select(field => (field.Field, field.EnvironmentVariable)).Should().Equal(
            (ServiceKeyFieldDto.ApiKey, "LASTFM_API_KEY"),
            (ServiceKeyFieldDto.SharedSecret, "LASTFM_SHARED_SECRET"));
        keys.Services[1].Fields.Should().ContainSingle().Which.MaxLength.Should().Be(64);
    }

    [Test]
    public async Task SaveServiceKey_FanartTv_StoresItEncryptedAndNeverReturnsIt()
    {
        HttpResponseMessage response = await _admin.PutAsJsonAsync(
            $"{Path}/FanartTv",
            new { apiKey = $" {FanartTvKey} " });
        string body = await response.Content.ReadAsStringAsync();
        string list = await _admin.GetStringAsync(Path);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        body.Should().NotContain(FanartTvKey);
        list.Should().NotContain(FanartTvKey);
        ServiceKeyDto saved =
            (await response.Content.ReadFromJsonAsync<ServiceKeyDto>(HttpClientExtensions.JsonOptions))!;
        saved.Status.Should().Be(ServiceKeyStatusDto.NotTested);
        saved.Source.Should().Be(ServiceKeySourceDto.Settings);
        saved.Fields.Single().IsSet.Should().BeTrue();
        saved.UpdatedAt.Should().NotBeNull();
        await using AsyncServiceScope scope = _factory.Services.CreateAsyncScope();
        ServiceKey stored = await scope.ServiceProvider.GetRequiredService<WaveMpDbContext>().ServiceKeys
            .SingleAsync(key => key.Service == ExternalService.FanartTv);
        stored.ProtectedValues.Should().NotContain(FanartTvKey);
        stored.UserId.Should().BeNull();
        (await _admin.GetJsonAsync<ArtistPictureSettingsDto>("/api/v1/settings/artist-pictures"))
            .FanartTvApiKeySet.Should().BeTrue();
    }

    [TestCase("key with spaces", "apiKey", ValidationErrorCodeDto.InvalidFormat)]
    [TestCase("key-with-dash", "apiKey", ValidationErrorCodeDto.InvalidFormat)]
    [TestCase(
        "abcdefghijabcdefghijabcdefghijabcdefghijabcdefghijabcdefghij12345",
        "apiKey",
        ValidationErrorCodeDto.MaxLength)]
    public async Task SaveServiceKey_InvalidValue_ReturnsTheCodeWithoutTheValue(
        string value,
        string field,
        ValidationErrorCodeDto code)
    {
        HttpResponseMessage response = await _admin.PutAsJsonAsync($"{Path}/FanartTv", new { apiKey = value });
        string body = await response.Content.ReadAsStringAsync();

        body.Should().NotContain(value);
        IReadOnlyList<ValidationErrorDto> errors = await response.ShouldBeValidationProblemAsync();
        errors.Select(error => (error.Field, error.Code)).Should().Equal((field, code));
        (await _admin.GetJsonAsync<ServiceKeysDto>(Path)).Services[1].Status.Should().Be(ServiceKeyStatusDto.NotSet);
    }

    [Test]
    public async Task SaveServiceKey_LastFmWithoutSecret_RequiresIt()
    {
        HttpResponseMessage response = await _admin.PutAsJsonAsync($"{Path}/LastFm", new { apiKey = LastFmKey });

        IReadOnlyList<ValidationErrorDto> errors = await response.ShouldBeValidationProblemAsync();
        errors.Select(error => (error.Field, error.Code))
            .Should().Equal(("sharedSecret", ValidationErrorCodeDto.Required));
    }

    [Test]
    public async Task SaveServiceKey_SharedSecretForFanartTv_IsAnInvalidValue()
    {
        HttpResponseMessage response = await _admin.PutAsJsonAsync(
            $"{Path}/FanartTv",
            new { apiKey = FanartTvKey, sharedSecret = "secret" });

        IReadOnlyList<ValidationErrorDto> errors = await response.ShouldBeValidationProblemAsync();
        errors.Select(error => (error.Field, error.Code))
            .Should().Equal(("sharedSecret", ValidationErrorCodeDto.InvalidValue));
    }

    [Test]
    public async Task SaveServiceKey_UnknownService_ReturnsBadRequest()
    {
        HttpResponseMessage response = await _admin.PutAsJsonAsync($"{Path}/Spotify", new { apiKey = "x" });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task TestServiceKey_FanartTvAcceptsTheKey_IsWorking()
    {
        await _admin.PutAsJsonAsync($"{Path}/FanartTv", new { apiKey = FanartTvKey });
        _factory.ArtistLookups.OnJson(FanartTvAddress, """{ "name": "Various Artists" }""");

        ServiceKeyDto tested = await PostAsync($"{Path}/FanartTv/tests");

        tested.Status.Should().Be(ServiceKeyStatusDto.Working);
        tested.Failure.Should().BeNull();
        tested.TestedAt.Should().NotBeNull();
        SimulatedRequestHeaders().Should().Contain("api-key", FanartTvKey);
        (await _admin.GetJsonAsync<ServiceKeysDto>(Path)).Services[1].Status.Should().Be(ServiceKeyStatusDto.Working);
    }

    [Test]
    public async Task TestServiceKey_FanartTvRefusesTheKey_IsFailedAsRejected()
    {
        await _admin.PutAsJsonAsync($"{Path}/FanartTv", new { apiKey = FanartTvKey });
        _factory.ArtistLookups.OnJson(FanartTvAddress, """{ "status": "error" }""", HttpStatusCode.Unauthorized);

        ServiceKeyDto tested = await PostAsync($"{Path}/FanartTv/tests");

        tested.Status.Should().Be(ServiceKeyStatusDto.Failed);
        tested.Failure.Should().Be(ServiceKeyFailureDto.Rejected);
    }

    [Test]
    public async Task TestServiceKey_AcoustIdRefusesTheKey_IsFailedAsRejected()
    {
        await _admin.PutAsJsonAsync($"{Path}/AcoustId", new { apiKey = "AcoustIdKey1" });
        _factory.ArtistLookups.OnJson(
            "https://api.acoustid.org/v2/lookup",
            """{ "status": "error", "error": { "code": 4, "message": "invalid API key" } }""",
            HttpStatusCode.BadRequest);

        ServiceKeyDto tested = await PostAsync($"{Path}/AcoustId/tests");

        tested.Status.Should().Be(ServiceKeyStatusDto.Failed);
        tested.Failure.Should().Be(ServiceKeyFailureDto.Rejected);
        _factory.ArtistLookups.Requests.Should().ContainSingle().Which.Url.Query.Should().NotContain("AcoustIdKey1");
    }

    [Test]
    public async Task TestServiceKey_DiscogsAcceptsTheToken_IsWorking()
    {
        await _admin.PutAsJsonAsync($"{Path}/Discogs", new { apiKey = "DiscogsToken1" });
        _factory.ArtistLookups.OnJson("https://api.discogs.com/oauth/identity", """{ "id": 1, "username": "a" }""");

        ServiceKeyDto tested = await PostAsync($"{Path}/Discogs/tests");

        tested.Status.Should().Be(ServiceKeyStatusDto.Working);
        SimulatedRequestHeaders().Should().Contain("Authorization", "Discogs token=DiscogsToken1");
    }

    [Test]
    public async Task TestServiceKey_LastFm_TestsTheSavedAccountAndEnablesTheConnection()
    {
        _factory.LastFm.CheckApiAccountAsync(LastFmKey, LastFmSecret, Arg.Any<CancellationToken>())
            .Returns(ServiceKeyTestResult.Working);
        HttpResponseMessage saved = await _admin.PutAsJsonAsync(
            $"{Path}/LastFm",
            new { apiKey = LastFmKey, sharedSecret = LastFmSecret });

        ServiceKeyDto tested = await PostAsync($"{Path}/LastFm/tests");
        ScrobblingDto scrobbling = await _user.GetJsonAsync<ScrobblingDto>("/api/v1/me/scrobbling");

        saved.StatusCode.Should().Be(HttpStatusCode.OK);
        tested.Status.Should().Be(ServiceKeyStatusDto.Working);
        scrobbling.Services[0].IsAvailable.Should().BeTrue();
        scrobbling.Services[0].AuthorizationUrl!.Query.Should().Contain(LastFmKey);
    }

    [Test]
    public async Task SaveServiceKey_OnlyTheApiKeyChanged_KeepsTheStoredSecret()
    {
        await _admin.PutAsJsonAsync($"{Path}/LastFm", new { apiKey = LastFmKey, sharedSecret = LastFmSecret });

        HttpResponseMessage changed = await _admin.PutAsJsonAsync(
            $"{Path}/LastFm",
            new { apiKey = "NewKey1", sharedSecret = "" });
        await PostAsync($"{Path}/LastFm/tests");

        changed.StatusCode.Should().Be(HttpStatusCode.OK);
        await _factory.LastFm.Received(1)
            .CheckApiAccountAsync("NewKey1", LastFmSecret, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task DeleteServiceKey_StoredKeys_RemovesThemAndTheFeaturesAreOff()
    {
        await _admin.PutAsJsonAsync($"{Path}/LastFm", new { apiKey = LastFmKey, sharedSecret = LastFmSecret });

        HttpResponseMessage removed = await _admin.DeleteAsync($"{Path}/LastFm");
        HttpResponseMessage again = await _admin.DeleteAsync($"{Path}/LastFm");
        HttpResponseMessage test = await _admin.PostAsync($"{Path}/LastFm/tests", null);

        removed.StatusCode.Should().Be(HttpStatusCode.NoContent);
        await again.ShouldBeProblemAsync(HttpStatusCode.NotFound, "key.not_set");
        await test.ShouldBeProblemAsync(HttpStatusCode.Conflict, "key.not_set");
        (await _user.GetJsonAsync<ScrobblingDto>("/api/v1/me/scrobbling")).Services[0].IsAvailable
            .Should().BeFalse();
    }

    [Test]
    public async Task UpdateArtistPictureSettings_KeyOfOlderClients_GoesToTheSettingsOfServices()
    {
        HttpResponseMessage set = await _admin.SendJsonAsync(
            "PATCH",
            "/api/v1/settings/artist-pictures",
            $$"""{ "fanartTvApiKey": "{{FanartTvKey}}" }""");
        ServiceKeysDto afterSet = await _admin.GetJsonAsync<ServiceKeysDto>(Path);
        await _admin.SendJsonAsync("PATCH", "/api/v1/settings/artist-pictures", """{ "fanartTvApiKey": "" }""");
        ServiceKeysDto afterRemove = await _admin.GetJsonAsync<ServiceKeysDto>(Path);

        set.StatusCode.Should().Be(HttpStatusCode.OK);
        afterSet.Services[1].Status.Should().Be(ServiceKeyStatusDto.NotTested);
        afterRemove.Services[1].Status.Should().Be(ServiceKeyStatusDto.NotSet);
    }

    [TestCase("GET", "")]
    [TestCase("PUT", "/FanartTv")]
    [TestCase("DELETE", "/FanartTv")]
    [TestCase("POST", "/FanartTv/tests")]
    public async Task ServiceKeys_AsListener_ReturnsForbidden(string method, string path)
    {
        HttpResponseMessage response = await _user.SendJsonAsync(
            method,
            Path + path,
            method == "PUT" ? $$"""{ "apiKey": "{{FanartTvKey}}" }""" : null);

        await response.ShouldBeProblemAsync(HttpStatusCode.Forbidden, "auth.forbidden");
        (await _admin.GetJsonAsync<ServiceKeysDto>(Path)).Services[1].Status.Should().Be(ServiceKeyStatusDto.NotSet);
    }

    [Test]
    public async Task ServiceKeys_WithoutSession_ReturnsUnauthorized()
    {
        HttpResponseMessage response = await _anonymous.GetAsync(Path);

        await response.ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "auth.unauthorized");
    }

    [Test]
    public async Task LastFmFromEnvironmentVariables_ReplaceTheSettingsAndCannotBeChanged()
    {
        ILastFmClient lastFm = WaveMpWebApplicationFactory.CreateLastFm();
        lastFm.CheckApiAccountAsync("EnvKey", "EnvSecret", Arg.Any<CancellationToken>())
            .Returns(ServiceKeyTestResult.Rejected);
        await using WaveMpWebApplicationFactory factory = new(
            EnvironmentDatabaseName,
            freshDatabase: true,
            settings: new Dictionary<string, string?>
            {
                ["LASTFM_API_KEY"] = " EnvKey ",
                ["LASTFM_SHARED_SECRET"] = "EnvSecret",
            },
            lastFm: lastFm);
        using HttpClient admin = await factory.CreateAdminClientAsync();

        ServiceKeysDto keys = await admin.GetJsonAsync<ServiceKeysDto>(Path);
        HttpResponseMessage save = await admin.PutAsJsonAsync(
            $"{Path}/LastFm",
            new { apiKey = LastFmKey, sharedSecret = LastFmSecret });
        HttpResponseMessage delete = await admin.DeleteAsync($"{Path}/LastFm");
        HttpResponseMessage test = await admin.PostAsync($"{Path}/LastFm/tests", null);

        keys.Services[0].Source.Should().Be(ServiceKeySourceDto.Environment);
        keys.Services[0].Status.Should().Be(ServiceKeyStatusDto.NotTested);
        (await admin.GetStringAsync(Path)).Should().NotContain("EnvKey").And.NotContain("EnvSecret");
        await save.ShouldBeProblemAsync(HttpStatusCode.Conflict, "key.set_by_environment");
        await delete.ShouldBeProblemAsync(HttpStatusCode.Conflict, "key.set_by_environment");
        ServiceKeyDto tested = (await test.Content.ReadFromJsonAsync<ServiceKeyDto>(HttpClientExtensions.JsonOptions))!;
        tested.Failure.Should().Be(ServiceKeyFailureDto.Rejected);
        await factory.DeleteDatabaseAsync();
    }

    [Test]
    public async Task Start_WithTheKeyOfAnEarlierVersion_MovesItIntoTheSettingsOfServices()
    {
        await using (WaveMpWebApplicationFactory earlier = new(
            UpgradeDatabaseName,
            freshDatabase: true,
            settings: NoLastFmVariables()))
        {
            using HttpClient admin = await earlier.CreateAdminClientAsync();
            await using AsyncServiceScope scope = earlier.Services.CreateAsyncScope();
            WaveMpDbContext db = scope.ServiceProvider.GetRequiredService<WaveMpDbContext>();
            // What an earlier version left: the key in plain text in the settings of the artist pictures.
            await db.ServerSettings.Where(setting => setting.Key == "artist-pictures").ExecuteDeleteAsync();
            db.ServerSettings.Add(new ServerSetting
            {
                Key = "artist-pictures",
                Value = $$"""{"onlineLookupEnabled":true,"fanartTvApiKey":"{{FanartTvKey}}"}""",
                UpdatedAt = DateTimeOffset.UtcNow.AddDays(-1),
            });
            await db.SaveChangesAsync();
        }

        await using WaveMpWebApplicationFactory upgraded = new(UpgradeDatabaseName, settings: NoLastFmVariables());
        using HttpClient client = await upgraded.CreateAdminClientAsync();

        ServiceKeysDto keys = await client.GetJsonAsync<ServiceKeysDto>(Path);
        ArtistPictureSettingsDto pictures =
            await client.GetJsonAsync<ArtistPictureSettingsDto>("/api/v1/settings/artist-pictures");
        keys.Services[1].Status.Should().Be(ServiceKeyStatusDto.NotTested);
        pictures.Should().BeEquivalentTo(
            new ArtistPictureSettingsDto { OnlineLookupEnabled = true, FanartTvApiKeySet = true });
        await using (AsyncServiceScope scope = upgraded.Services.CreateAsyncScope())
        {
            WaveMpDbContext db = scope.ServiceProvider.GetRequiredService<WaveMpDbContext>();
            (await db.ServerSettings.SingleAsync(setting => setting.Key == "artist-pictures")).Value
                .Should().NotContain(FanartTvKey);
            (await db.ServiceKeys.SingleAsync()).ProtectedValues.Should().NotContain(FanartTvKey);
        }

        upgraded.ArtistLookups.OnJson(FanartTvAddress, "{}", HttpStatusCode.NotFound);
        HttpResponseMessage test = await client.PostAsync($"{Path}/FanartTv/tests", null);
        (await test.Content.ReadFromJsonAsync<ServiceKeyDto>(HttpClientExtensions.JsonOptions))!.Status
            .Should().Be(ServiceKeyStatusDto.Working);
        upgraded.ArtistLookups.Requests.Should().ContainSingle()
            .Which.Headers.Should().Contain("api-key", FanartTvKey);
        await upgraded.DeleteDatabaseAsync();
    }

    private async Task<ServiceKeyDto> PostAsync(string path)
    {
        HttpResponseMessage response = await _admin.PostAsync(path, null);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<ServiceKeyDto>(HttpClientExtensions.JsonOptions))!;
    }

    private IReadOnlyDictionary<string, string> SimulatedRequestHeaders()
    {
        return _factory.ArtistLookups.Requests.Should().ContainSingle().Subject.Headers;
    }

    private static Dictionary<string, string?> NoLastFmVariables()
    {
        return new Dictionary<string, string?>
        {
            ["LASTFM_API_KEY"] = string.Empty,
            ["LASTFM_SHARED_SECRET"] = string.Empty,
        };
    }
}
