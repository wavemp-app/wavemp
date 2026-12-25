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
        return HttpUtility.ParseQueryString(authorization.Value!.Url.Query)["state"]!;
    }

    private IYouTubeConnectionService Service()
    {
        return _harness.Get<IYouTubeConnectionService>();
    }
}
