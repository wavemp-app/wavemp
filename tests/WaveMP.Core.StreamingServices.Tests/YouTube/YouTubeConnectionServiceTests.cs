using System.Collections.Specialized;
using System.Net;
using System.Web;
using AwesomeAssertions;
using WaveMP.Core.ServiceKeys.Definitions;
using WaveMP.Core.ServiceKeys.Testers;
using WaveMP.Core.ServiceKeys.Values;
using WaveMP.Core.StreamingServices.Results;
using WaveMP.Core.StreamingServices.Tests.Fakes;
using WaveMP.Core.StreamingServices.YouTube;
using WaveMP.Core.Users.Users;
using WaveMP.Data.Entities;
using WaveMP.Testing.Http;

namespace WaveMP.Core.StreamingServices.Tests.YouTube;

/// <summary>
/// The Google account of a profile for the import of its YouTube playlists, against the fake of the OAuth endpoints of
/// Google and the YouTube Data API.
/// </summary>
[TestFixture]
public class YouTubeConnectionServiceTests
{
    private const string RedirectUri = "https://wavemp.example/settings/streaming/youtube";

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
    public async Task GetStateAsync_WithoutClientOfTheServer_IsNotConfigured()
    {
        YouTubeConnectionState state = await Service().GetStateAsync(_profile);

        state.Status.Should().Be(YouTubeConnectionStatus.NotConfigured);
        (await Service().CreateAuthorizationAsync(_profile, RedirectUri)).Status
            .Should().Be(StreamingStatus.NotConfigured);
    }

    [Test]
    public async Task CreateAuthorizationAsync_Client_AsksGoogleForReadAccessOfflineWithAStateOfTheProfile()
    {
        _harness.SetYouTubeClient();

        StreamingResult<YouTubeAuthorization> result = await Service().CreateAuthorizationAsync(_profile, RedirectUri);

        result.IsDone.Should().BeTrue();
        Uri url = result.Value!.Url;
        url.GetLeftPart(UriPartial.Path).Should().Be("https://accounts.google.com/o/oauth2/v2/auth");
        NameValueCollection query = HttpUtility.ParseQueryString(url.Query);
        query["response_type"].Should().Be("code");
        query["client_id"].Should().Be(StreamingHarness.GoogleClientId);
        query["redirect_uri"].Should().Be(RedirectUri);
        query["scope"].Should().Be("https://www.googleapis.com/auth/youtube.readonly");
        query["access_type"].Should().Be("offline");
        query["prompt"].Should().Be("consent");
        query["state"].Should().NotBeNullOrEmpty();
        query["code_challenge_method"].Should().Be("S256");
        query["code_challenge"].Should().MatchRegex("^[A-Za-z0-9_-]{43}$");
        query["code_verifier"].Should().BeNull();
        result.Value.ExpiresAt.Should().Be(_harness.Clock.GetUtcNow() + YouTubeAuthorizationStates.Lifetime);
        _harness.Web.Requests.Should().BeEmpty();
        (await Service().GetStateAsync(_profile)).Status.Should().Be(YouTubeConnectionStatus.NotConnected);
    }

    [Test]
    public async Task ConnectAsync_CodeOfGoogle_StoresTheRefreshTokenEncryptedWithTheChannel()
    {
        _harness.SetYouTubeClient();
        string state = await StateAsync(_profile);

        YouTubeConnectResult result = await Service().ConnectAsync(_profile, FakeYouTubeDataApi.ValidCode, state);

        result.Status.Should().Be(YouTubeConnectStatus.Connected);
        result.State.Should().BeEquivalentTo(new
        {
            Status = YouTubeConnectionStatus.Connected,
            AccountName = "Anna",
            ConnectedAt = (DateTimeOffset?)_harness.Clock.GetUtcNow(),
        });
        StreamingConnection stored = (await _harness.Connections.FindAsync(_profile, StreamingService.YouTube))!;
        stored.ProtectedCredential.Should().NotContain("google-refresh");
        _harness.Get<IYouTubeCredentialProtector>().Unprotect(stored.ProtectedCredential)
            .Should().Be(new YouTubeCredential(StreamingHarness.GoogleClientId, "google-refresh-1"));
        NameValueCollection form = _harness.YouTube.TokenForms.Single();
        form["grant_type"].Should().Be("authorization_code");
        form["redirect_uri"].Should().Be(RedirectUri);
        form["code_verifier"].Should().MatchRegex("^[A-Za-z0-9._~-]{43,128}$");
        form["client_secret"].Should().Be(StreamingHarness.GoogleClientSecret);
        (await _harness.Connections.FindAsync(_profile, StreamingService.Spotify)).Should().BeNull();
    }

    [Test]
    public async Task ConnectAsync_StateOfAnotherProfileOrChanged_IsInvalidAndAsksGoogleNothing()
    {
        _harness.SetYouTubeClient();
        string state = await StateAsync(_other);

        YouTubeConnectResult other = await Service().ConnectAsync(_profile, FakeYouTubeDataApi.ValidCode, state);
        YouTubeConnectResult changed = await Service().ConnectAsync(
            _profile,
            FakeYouTubeDataApi.ValidCode,
            state + "x");

        other.Status.Should().Be(YouTubeConnectStatus.InvalidState);
        changed.Status.Should().Be(YouTubeConnectStatus.InvalidState);
        _harness.Web.Requests.Should().BeEmpty();
    }

    [Test]
    public async Task ConnectAsync_CodeGoogleRefuses_IsRejected()
    {
        _harness.SetYouTubeClient();

        YouTubeConnectResult result = await Service().ConnectAsync(_profile, "used-code", await StateAsync(_profile));

        result.Status.Should().Be(YouTubeConnectStatus.Rejected);
        (await _harness.Connections.FindAsync(_profile, StreamingService.YouTube)).Should().BeNull();
    }

    [Test]
    public async Task GetStateAsync_ClientOfTheServerChanged_IsAuthorizationFailed()
    {
        _harness.SetYouTubeClient();
        await _harness.ConnectYouTubeAsync(_profile);

        _harness.SetYouTubeClient("999999999999-other.apps.googleusercontent.com");

        (await Service().GetStateAsync(_profile)).Status.Should().Be(YouTubeConnectionStatus.AuthorizationFailed);
    }

    [Test]
    public async Task TestAsync_GoogleRefusesTheRefreshToken_MarksTheConnectionAsFailed()
    {
        _harness.SetYouTubeClient();
        await _harness.ConnectYouTubeAsync(_profile);
        _harness.YouTube.ExpireAccessTokens();
        _harness.YouTube.RefuseRefresh = true;

        StreamingResult<YouTubeConnectionState> result = await Service().TestAsync(_profile);

        result.Value!.Status.Should().Be(YouTubeConnectionStatus.AuthorizationFailed);
        (await _harness.Connections.FindAsync(_profile, StreamingService.YouTube))!.Status
            .Should().Be(StreamingConnectionStatus.AuthorizationFailed);
    }

    [Test]
    public async Task TestAsync_ExpiredAccessToken_RefreshesAndRecordsTheChannel()
    {
        _harness.SetYouTubeClient();
        await _harness.ConnectYouTubeAsync(_profile);
        _harness.YouTube.ExpireAccessTokens();
        _harness.YouTube.ChannelTitle = "Anna Music";

        StreamingResult<YouTubeConnectionState> result = await Service().TestAsync(_profile);

        result.Value.Should().BeEquivalentTo(new
        {
            Status = YouTubeConnectionStatus.Connected,
            AccountName = "Anna Music",
        });
        _harness.YouTube.TokenForms.Select(form => form["grant_type"])
            .Should().Equal("authorization_code", "refresh_token");
    }

    [Test]
    public async Task DisconnectAsync_Connected_RemovesTheConnectionAndRevokesTheAccessAtGoogle()
    {
        _harness.SetYouTubeClient();
        await _harness.ConnectYouTubeAsync(_profile);

        bool removed = await Service().DisconnectAsync(_profile);
        bool again = await Service().DisconnectAsync(_profile);

        removed.Should().BeTrue();
        again.Should().BeFalse();
        _harness.YouTube.Revoked.Should().Equal("google-refresh-1");
        (await Service().GetStateAsync(_profile)).Status.Should().Be(YouTubeConnectionStatus.NotConnected);
    }

    [Test]
    public async Task ProfileDeletion_Connected_RevokesTheAccessAtGoogleBeforeTheProfileGoes()
    {
        _harness.SetYouTubeClient();
        await _harness.ConnectYouTubeAsync(_profile);
        await _harness.ConnectYouTubeAsync(_other);

        foreach (IProfileDeletionStep step in _harness.Get<IEnumerable<IProfileDeletionStep>>())
        {
            await step.BeforeDeleteAsync(_profile);
        }

        _harness.YouTube.Revoked.Should().ContainSingle();
        (await Service().GetStateAsync(_profile)).Status.Should().Be(YouTubeConnectionStatus.NotConnected);
        (await Service().GetStateAsync(_other)).Status.Should().Be(YouTubeConnectionStatus.Connected);
    }

    [Test]
    public async Task ConnectAsync_CodeWithoutTheVerifierOfItsChallenge_IsRejected()
    {
        _harness.SetYouTubeClient();
        string first = await StateAsync(_profile);
        string second = await StateAsync(_profile);

        // Google sent the code to the second authorization, the answer comes with the state of the first one.
        YouTubeConnectResult result = await Service().ConnectAsync(_profile, FakeYouTubeDataApi.ValidCode, first);

        result.Status.Should().Be(YouTubeConnectStatus.Rejected);
        second.Should().NotBe(first);
        (await _harness.Connections.FindAsync(_profile, StreamingService.YouTube)).Should().BeNull();
    }

    [Test]
    public async Task ConnectAsync_StateUsedAlready_IsInvalidAndAsksGoogleNothing()
    {
        _harness.SetYouTubeClient();
        string state = await StateAsync(_profile);
        (await Service().ConnectAsync(_profile, FakeYouTubeDataApi.ValidCode, state)).Status
            .Should().Be(YouTubeConnectStatus.Connected);
        int requests = _harness.Web.Requests.Count;

        YouTubeConnectResult again = await Service().ConnectAsync(_profile, FakeYouTubeDataApi.ValidCode, state);

        again.Status.Should().Be(YouTubeConnectStatus.InvalidState);
        _harness.Web.Requests.Count.Should().Be(requests);
        _harness.YouTube.TokenForms.Should().ContainSingle();
    }

    [Test]
    public async Task ConnectAsync_StateRefusedOnce_IsUsedUpAsWell()
    {
        _harness.SetYouTubeClient();
        string state = await StateAsync(_profile);
        (await Service().ConnectAsync(_profile, "used-code", state)).Status
            .Should().Be(YouTubeConnectStatus.Rejected);

        YouTubeConnectResult again = await Service().ConnectAsync(_profile, FakeYouTubeDataApi.ValidCode, state);

        again.Status.Should().Be(YouTubeConnectStatus.InvalidState);
    }

    [Test]
    public async Task ConnectAsync_ExpiredState_IsInvalidAndAsksGoogleNothing()
    {
        _harness.SetYouTubeClient();
        string state = await StateAsync(_profile);

        _harness.Clock.Advance(YouTubeAuthorizationStates.Lifetime + TimeSpan.FromSeconds(1));
        YouTubeConnectResult result = await Service().ConnectAsync(_profile, FakeYouTubeDataApi.ValidCode, state);

        result.Status.Should().Be(YouTubeConnectStatus.InvalidState);
        _harness.Web.Requests.Should().BeEmpty();
    }

    [Test]
    public async Task ConnectAsync_StateOfAnotherProfile_StaysValidForThatProfile()
    {
        _harness.SetYouTubeClient();
        string state = await StateAsync(_other);

        YouTubeConnectResult foreign = await Service().ConnectAsync(_profile, FakeYouTubeDataApi.ValidCode, state);
        YouTubeConnectResult own = await Service().ConnectAsync(_other, FakeYouTubeDataApi.ValidCode, state);

        foreign.Status.Should().Be(YouTubeConnectStatus.InvalidState);
        own.Status.Should().Be(YouTubeConnectStatus.Connected);
    }

    [Test]
    public async Task Take_StateOfTheServerBeforeItsRestart_IsInvalid()
    {
        _harness.SetYouTubeClient();
        string state = await StateAsync(_profile);

        // The same keys of Data Protection, but the sign-ins the server remembered are gone.
        YouTubeAuthorizationStates restarted = new(
            _harness.Get<Microsoft.AspNetCore.DataProtection.IDataProtectionProvider>(),
            _harness.Clock);

        restarted.Take(_profile, state).Should().BeNull();
        (await Service().ConnectAsync(_profile, FakeYouTubeDataApi.ValidCode, state)).Status
            .Should().Be(YouTubeConnectStatus.Connected);
    }

    [TestCase("https://wavemp.example/youtube")]
    [TestCase("https://wavemp.example/settings/streaming/youtube/")]
    [TestCase("https://wavemp.example/settings/streaming/spotify")]
    [TestCase("https://wavemp.example/settings/streaming/youtube?next=/admin")]
    [TestCase("https://wavemp.example/settings/streaming/youtube?")]
    [TestCase("https://wavemp.example/settings/streaming/youtube#done")]
    [TestCase("https://anna@wavemp.example/settings/streaming/youtube")]
    [TestCase("ftp://wavemp.example/settings/streaming/youtube")]
    [TestCase("/settings/streaming/youtube")]
    public async Task CreateAuthorizationAsync_ReturnAddressWithAnotherPathOrParts_IsInvalid(string redirectUri)
    {
        _harness.SetYouTubeClient();

        StreamingResult<YouTubeAuthorization> result = await Service().CreateAuthorizationAsync(
            _profile,
            redirectUri);

        result.Status.Should().Be(StreamingStatus.InvalidReturnAddress);
    }

    [TestCase(
        "https://WaveMP.Example:443/settings/streaming/youtube",
        "https://wavemp.example/settings/streaming/youtube")]
    [TestCase(
        "http://localhost:5173/settings/streaming/youtube",
        "http://localhost:5173/settings/streaming/youtube")]
    public async Task CreateAuthorizationAsync_ReturnAddress_KeepsItsOriginWithTheFixedPath(
        string redirectUri,
        string expected)
    {
        _harness.SetYouTubeClient();

        StreamingResult<YouTubeAuthorization> result = await Service().CreateAuthorizationAsync(
            _profile,
            redirectUri);

        HttpUtility.ParseQueryString(result.Value!.Url.Query)["redirect_uri"].Should().Be(expected);
    }

    [Test]
    public async Task ConnectAsync_SameAccountAgain_RevokesNothingAndTheNewConnectionWorks()
    {
        _harness.SetYouTubeClient();
        await _harness.ConnectYouTubeAsync(_profile);

        await _harness.ConnectYouTubeAsync(_profile);
        _harness.YouTube.ExpireAccessTokens();

        _harness.YouTube.Revoked.Should().BeEmpty();
        (await Service().TestAsync(_profile)).Value!.Status.Should().Be(YouTubeConnectionStatus.Connected);
    }

    [Test]
    public async Task ConnectAsync_AnotherChannel_RevokesTheReplacedTokenAndTheNewConnectionWorks()
    {
        _harness.SetYouTubeClient();
        await _harness.ConnectYouTubeAsync(_profile);
        _harness.YouTube.ChannelId = "UCbert";
        _harness.YouTube.ChannelTitle = "Bert";

        await _harness.ConnectYouTubeAsync(_profile);
        _harness.YouTube.ExpireAccessTokens();

        _harness.YouTube.Revoked.Should().Equal("google-refresh-1");
        (await Service().TestAsync(_profile)).Value.Should().BeEquivalentTo(new
        {
            Status = YouTubeConnectionStatus.Connected,
            AccountName = "Bert",
        });
    }

    [Test]
    public async Task ConnectAsync_ClientOfTheServerChanged_RevokesTheTokenOfTheOldClient()
    {
        const string OtherClient = "999999999999-other.apps.googleusercontent.com";
        _harness.SetYouTubeClient();
        await _harness.ConnectYouTubeAsync(_profile);
        _harness.SetYouTubeClient(OtherClient);
        _harness.YouTube.ClientId = OtherClient;

        await _harness.ConnectYouTubeAsync(_profile);

        _harness.YouTube.Revoked.Should().Equal("google-refresh-1");
    }

    [Test]
    public async Task ConnectAsync_AccountWithoutAChannelAgain_RevokesNothing()
    {
        _harness.SetYouTubeClient();
        _harness.YouTube.ChannelTitle = null;
        await _harness.ConnectYouTubeAsync(_profile);
        _harness.YouTube.ChannelId = "UCbert";

        await _harness.ConnectYouTubeAsync(_profile);

        _harness.YouTube.Revoked.Should().BeEmpty();
    }

    [Test]
    public void ToString_AnswerOfAnAuthorization_HidesTheVerifier()
    {
        YouTubeAuthorizationAnswer answer = new(RedirectUri, "verifier-0123456789-0123456789-0123456789-0123");

        answer.ToString().Should().NotContain("verifier-0123456789").And.Contain(RedirectUri);
    }

    [Test]
    public async Task CheckAppAsync_ClientOfGoogle_IsWorkingOnlyWithTheRightSecret()
    {
        IYouTubeAccountsClient accounts = _harness.Get<IYouTubeAccountsClient>();

        ServiceKeyTestResult right = await accounts.CheckAppAsync(
            new YouTubeApp(StreamingHarness.GoogleClientId, StreamingHarness.GoogleClientSecret));
        ServiceKeyTestResult wrong = await accounts.CheckAppAsync(
            new YouTubeApp(StreamingHarness.GoogleClientId, "GOCSPX-wrong"));

        right.Should().Be(ServiceKeyTestResult.Working);
        wrong.Should().Be(ServiceKeyTestResult.Rejected);
        _harness.Connections.Stored.Should().BeEmpty();
    }

    [Test]
    public async Task Tester_ValuesOfTheSettings_ChecksTheClient()
    {
        IServiceKeyTester tester = _harness.Get<IEnumerable<IServiceKeyTester>>()
            .Single(candidate => candidate.Service == ExternalService.YouTube);

        ServiceKeyTestResult result = await tester.TestAsync(new ServiceKeyValues(
            new Dictionary<ServiceKeyField, string>
            {
                [ServiceKeyField.ClientId] = StreamingHarness.GoogleClientId,
                [ServiceKeyField.ClientSecret] = "GOCSPX-wrong",
            }));

        result.Should().Be(ServiceKeyTestResult.Rejected);
    }

    [TestCase(HttpStatusCode.BadRequest, "invalid_grant", ServiceKeyTestResult.Working)]
    [TestCase(HttpStatusCode.BadRequest, "redirect_uri_mismatch", ServiceKeyTestResult.Working)]
    [TestCase(HttpStatusCode.Unauthorized, "invalid_client", ServiceKeyTestResult.Rejected)]
    [TestCase(HttpStatusCode.BadRequest, "deleted_client", ServiceKeyTestResult.Rejected)]
    [TestCase(HttpStatusCode.InternalServerError, null, ServiceKeyTestResult.Unavailable)]
    public void CheckResultOf_AnswerOfGoogle_TellsWhetherTheClientWorks(
        HttpStatusCode status,
        string? error,
        ServiceKeyTestResult expected)
    {
        YouTubeAccountsClient.CheckResultOf(status, error).Should().Be(expected);
        YouTubeAccountsClient.CheckResultOf(null, null).Should().Be(ServiceKeyTestResult.Unavailable);
    }

    private async Task<string> StateAsync(Guid userId)
    {
        StreamingResult<YouTubeAuthorization> authorization = await Service().CreateAuthorizationAsync(
            userId,
            RedirectUri);
        return _harness.YouTube.Authorize(authorization.Value!.Url);
    }

    private IYouTubeConnectionService Service()
    {
        return _harness.Get<IYouTubeConnectionService>();
    }
}
