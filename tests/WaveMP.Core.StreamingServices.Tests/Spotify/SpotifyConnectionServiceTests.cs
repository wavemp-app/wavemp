using System.Net;
using System.Web;
using AwesomeAssertions;
using WaveMP.Core.StreamingServices.Results;
using WaveMP.Core.StreamingServices.Spotify;
using WaveMP.Core.StreamingServices.Tests.Fakes;
using WaveMP.Data.Entities;

namespace WaveMP.Core.StreamingServices.Tests.Spotify;

[TestFixture]
public class SpotifyConnectionServiceTests
{
    private const string RedirectUri = "https://wavemp.example/settings/streaming/spotify";
    private const string Me = """{"id": "anna", "display_name": "Anna", "product": "premium"}""";

    private readonly Guid _profile = Guid.NewGuid();
    private readonly Guid _other = Guid.NewGuid();
    private StreamingHarness _harness = null!;

    [SetUp]
    public void SetUp()
    {
        _harness = new StreamingHarness();
    }

    [TearDown]
    public void TearDown()
    {
        _harness.Dispose();
    }

    [Test]
    public async Task GetStateAsync_WithoutApp_IsNotConfigured()
    {
        SpotifyConnectionState state = await Service().GetStateAsync(_profile);

        state.Status.Should().Be(SpotifyConnectionStatus.NotConfigured);
        (await Service().CreateAuthorizationAsync(_profile, RedirectUri)).Status
            .Should().Be(StreamingStatus.NotConfigured);
    }

    [Test]
    public async Task CreateAuthorizationAsync_App_AsksSpotifyForTheScopesWithAStateOfTheProfile()
    {
        _harness.SetApp(_profile);

        StreamingResult<SpotifyAuthorization> result = await Service().CreateAuthorizationAsync(_profile, RedirectUri);

        result.IsDone.Should().BeTrue();
        Uri url = result.Value!.Url;
        url.GetLeftPart(UriPartial.Path).Should().Be("https://accounts.spotify.com/authorize");
        System.Collections.Specialized.NameValueCollection query = HttpUtility.ParseQueryString(url.Query);
        query["response_type"].Should().Be("code");
        query["client_id"].Should().Be(StreamingHarness.ClientId);
        query["redirect_uri"].Should().Be(RedirectUri);
        query["scope"].Should().Be(string.Join(' ', SpotifyEndpoints.Scopes));
        query["state"].Should().NotBeNullOrEmpty();
        result.Value.ExpiresAt.Should().Be(_harness.Clock.GetUtcNow() + SpotifyAuthorizationStates.Lifetime);
        _harness.Web.Requests.Should().BeEmpty();
    }

    [Test]
    public async Task ConnectAsync_AnswerOfSpotify_StoresOnlyTheEncryptedRefreshTokenAndTheAccount()
    {
        _harness.SetApp(_profile);
        _harness.IssueTokens();
        _harness.OnApi("me", Me);
        string state = await StateAsync(_profile);

        SpotifyConnectResult result = await Service().ConnectAsync(_profile, "the-code", state);

        result.Status.Should().Be(SpotifyConnectStatus.Connected);
        result.State!.Status.Should().Be(SpotifyConnectionStatus.Connected);
        result.State.AccountName.Should().Be("Anna");
        result.State.Premium.Should().BeTrue();
        _harness.TokenForms.Should().ContainSingle().Which.Should()
            .Contain("grant_type=authorization_code").And.Contain("code=the-code")
            .And.Contain("redirect_uri=" + Uri.EscapeDataString(RedirectUri));
        _harness.Web.Requests.First().Headers["Authorization"].Should().StartWith("Basic ");
        StreamingConnection stored = _harness.Connections.Stored.Should().ContainSingle().Subject;
        stored.UserId.Should().Be(_profile);
        stored.ProtectedCredential.Should().NotContain("refresh-1").And.NotContain("access-1");
        _harness.Get<ISpotifyCredentialProtector>().Unprotect(stored.ProtectedCredential)
            .Should().Be(new SpotifyCredential(StreamingHarness.ClientId, "refresh-1"));

        // The access token of the connection is used right away, without another token request.
        _harness.OnApi("me/player/devices", """{"devices": []}""");
        (await _harness.Get<ISpotifyRemote>().GetDevicesAsync(_profile)).IsDone.Should().BeTrue();
        _harness.TokenForms.Should().ContainSingle();
        _harness.Web.Requests.Last().Headers["Authorization"].Should().Be("Bearer access-1");
    }

    [Test]
    public async Task ConnectAsync_StateOfAnotherProfile_IsInvalidAndAsksSpotifyNothing()
    {
        _harness.SetApp(_profile);
        _harness.SetApp(_other);
        string state = await StateAsync(_other);

        SpotifyConnectResult result = await Service().ConnectAsync(_profile, "code", state);

        result.Status.Should().Be(SpotifyConnectStatus.InvalidState);
        _harness.Web.Requests.Should().BeEmpty();
        _harness.Connections.Stored.Should().BeEmpty();
    }

    [Test]
    public async Task ConnectAsync_ExpiredOrChangedState_IsInvalid()
    {
        _harness.SetApp(_profile);
        string state = await StateAsync(_profile);

        (await Service().ConnectAsync(_profile, "code", state[..^2] + "xx")).Status
            .Should().Be(SpotifyConnectStatus.InvalidState);
        (await Service().ConnectAsync(_profile, "code", "not a state")).Status
            .Should().Be(SpotifyConnectStatus.InvalidState);
        _harness.Clock.Advance(SpotifyAuthorizationStates.Lifetime + TimeSpan.FromSeconds(1));
        (await Service().ConnectAsync(_profile, "code", state)).Status
            .Should().Be(SpotifyConnectStatus.InvalidState);
        _harness.Web.Requests.Should().BeEmpty();
    }

    [Test]
    public async Task ConnectAsync_StateUsedAlready_IsInvalidAndAsksSpotifyNothing()
    {
        _harness.SetApp(_profile);
        _harness.IssueTokens();
        _harness.OnApi("me", Me);
        string state = await StateAsync(_profile);
        (await Service().ConnectAsync(_profile, "the-code", state)).Status
            .Should().Be(SpotifyConnectStatus.Connected);
        int requests = _harness.Web.Requests.Count;

        SpotifyConnectResult again = await Service().ConnectAsync(_profile, "the-code", state);

        again.Status.Should().Be(SpotifyConnectStatus.InvalidState);
        _harness.Web.Requests.Count.Should().Be(requests);
        _harness.TokenForms.Should().ContainSingle();
    }

    [Test]
    public async Task ConnectAsync_StateRefusedOnce_IsUsedUpAsWell()
    {
        _harness.SetApp(_profile);
        _harness.RefuseTokens();
        string state = await StateAsync(_profile);
        (await Service().ConnectAsync(_profile, "old-code", state)).Status
            .Should().Be(SpotifyConnectStatus.Rejected);
        _harness.IssueTokens();

        SpotifyConnectResult again = await Service().ConnectAsync(_profile, "the-code", state);

        again.Status.Should().Be(SpotifyConnectStatus.InvalidState);
    }

    [Test]
    public async Task ConnectAsync_StateOfAnotherProfile_StaysValidForThatProfile()
    {
        _harness.SetApp(_profile);
        _harness.SetApp(_other);
        _harness.IssueTokens();
        _harness.OnApi("me", Me);
        string state = await StateAsync(_other);

        SpotifyConnectResult foreign = await Service().ConnectAsync(_profile, "the-code", state);
        SpotifyConnectResult own = await Service().ConnectAsync(_other, "the-code", state);

        foreign.Status.Should().Be(SpotifyConnectStatus.InvalidState);
        own.Status.Should().Be(SpotifyConnectStatus.Connected);
    }

    [Test]
    public async Task Take_StateOfTheServerBeforeItsRestart_IsNull()
    {
        _harness.SetApp(_profile);
        string state = await StateAsync(_profile);

        // The same keys of Data Protection, but the sign-ins the server remembered are gone.
        SpotifyAuthorizationStates restarted = new(
            _harness.Get<Microsoft.AspNetCore.DataProtection.IDataProtectionProvider>(),
            _harness.Clock);

        restarted.Take(_profile, state).Should().BeNull();
        _harness.Get<SpotifyAuthorizationStates>().Take(_profile, state).Should().Be(RedirectUri);
    }

    [TestCase("https://wavemp.example/spotify/callback")]
    [TestCase("https://wavemp.example/settings/streaming/spotify/")]
    [TestCase("https://wavemp.example/settings/streaming/youtube")]
    [TestCase("https://wavemp.example/settings/streaming/spotify?next=/admin")]
    [TestCase("https://wavemp.example/settings/streaming/spotify#done")]
    [TestCase("https://anna@wavemp.example/settings/streaming/spotify")]
    [TestCase("ftp://wavemp.example/settings/streaming/spotify")]
    public async Task CreateAuthorizationAsync_ReturnAddressWithAnotherPathOrParts_IsInvalid(string redirectUri)
    {
        _harness.SetApp(_profile);

        StreamingResult<SpotifyAuthorization> result = await Service().CreateAuthorizationAsync(
            _profile,
            redirectUri);

        result.Status.Should().Be(StreamingStatus.InvalidReturnAddress);
    }

    [Test]
    public async Task CreateAuthorizationAsync_ReturnAddress_KeepsItsOriginWithTheFixedPath()
    {
        _harness.SetApp(_profile);

        StreamingResult<SpotifyAuthorization> result = await Service().CreateAuthorizationAsync(
            _profile,
            "http://127.0.0.1:5173/settings/streaming/spotify");

        HttpUtility.ParseQueryString(result.Value!.Url.Query)["redirect_uri"]
            .Should().Be("http://127.0.0.1:5173/settings/streaming/spotify");
    }

    [Test]
    public async Task ConnectAsync_CodeRefused_IsRejectedAndStoresNothing()
    {
        _harness.SetApp(_profile);
        _harness.RefuseTokens();
        string state = await StateAsync(_profile);

        SpotifyConnectResult result = await Service().ConnectAsync(_profile, "old-code", state);

        result.Status.Should().Be(SpotifyConnectStatus.Rejected);
        _harness.Connections.Stored.Should().BeEmpty();
    }

    [Test]
    public async Task ConnectAsync_SpotifyDown_IsUnavailable()
    {
        _harness.SetApp(_profile);
        _harness.RefuseTokens(HttpStatusCode.BadGateway);
        string state = await StateAsync(_profile);

        (await Service().ConnectAsync(_profile, "code", state)).Status.Should().Be(SpotifyConnectStatus.Unavailable);
    }

    [Test]
    public async Task ConnectAsync_Again_ReplacesTheConnection()
    {
        _harness.SetApp(_profile);
        await _harness.ConnectAsync(
            _profile,
            refreshToken: "old",
            status: StreamingConnectionStatus.AuthorizationFailed);
        _harness.IssueTokens();
        _harness.OnApi("me", """{"id": "anna2", "product": "free"}""");

        await Service().ConnectAsync(_profile, "code", await StateAsync(_profile));

        StreamingConnection stored = _harness.Connections.Stored.Should().ContainSingle().Subject;
        stored.Status.Should().Be(StreamingConnectionStatus.Active);
        stored.AccountName.Should().Be("anna2");
        stored.Premium.Should().BeFalse();
    }

    [Test]
    public async Task GetStateAsync_AppChangedAfterTheConnection_IsAuthorizationFailed()
    {
        _harness.SetApp(_profile, "otherApp");
        await _harness.ConnectAsync(_profile);

        (await Service().GetStateAsync(_profile)).Status.Should().Be(SpotifyConnectionStatus.AuthorizationFailed);
        (await Service().GetStateAsync(_other)).Status.Should().Be(SpotifyConnectionStatus.NotConfigured);
    }

    [Test]
    public async Task DisconnectAsync_Connected_RemovesTheConnectionOfTheProfileOnly()
    {
        _harness.SetApp(_profile);
        _harness.SetApp(_other);
        await _harness.ConnectAsync(_profile);
        await _harness.ConnectAsync(_other);

        (await Service().DisconnectAsync(_profile)).Should().BeTrue();
        (await Service().DisconnectAsync(_profile)).Should().BeFalse();

        (await Service().GetStateAsync(_profile)).Status.Should().Be(SpotifyConnectionStatus.NotConnected);
        (await Service().GetStateAsync(_other)).Status.Should().Be(SpotifyConnectionStatus.Connected);
    }

    [Test]
    public async Task TestAsync_Connected_RecordsTheAccountOfSpotify()
    {
        _harness.SetApp(_profile);
        await _harness.ConnectAsync(_profile);
        _harness.IssueTokens();
        _harness.OnApi("me", """{"id": "anna", "display_name": "Anna Lena", "product": "free"}""");

        StreamingResult<SpotifyConnectionState> result = await Service().TestAsync(_profile);

        result.Value!.AccountName.Should().Be("Anna Lena");
        result.Value.Premium.Should().BeFalse();
        _harness.TokenForms.Should().ContainSingle().Which.Should().Contain("refresh_token=stored-refresh");
    }

    [Test]
    public async Task TestAsync_RefreshTokenRefused_MarksTheConnectionAsFailed()
    {
        _harness.SetApp(_profile);
        await _harness.ConnectAsync(_profile);
        _harness.RefuseTokens();

        StreamingResult<SpotifyConnectionState> result = await Service().TestAsync(_profile);

        result.Value!.Status.Should().Be(SpotifyConnectionStatus.AuthorizationFailed);
        _harness.Connections.Stored.Single().Status.Should().Be(StreamingConnectionStatus.AuthorizationFailed);
    }

    [Test]
    public async Task TestAsync_NotConnected_IsNotConnected()
    {
        _harness.SetApp(_profile);

        (await Service().TestAsync(_profile)).Status.Should().Be(StreamingStatus.NotConnected);
    }

    private ISpotifyConnectionService Service()
    {
        return _harness.Get<ISpotifyConnectionService>();
    }

    private async Task<string> StateAsync(Guid userId)
    {
        StreamingResult<SpotifyAuthorization> result = await Service().CreateAuthorizationAsync(userId, RedirectUri);
        return HttpUtility.ParseQueryString(result.Value!.Url.Query)["state"]!;
    }
}
