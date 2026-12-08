using System.Net;
using System.Text;
using AwesomeAssertions;
using WaveMP.Core.ServiceKeys.Definitions;
using WaveMP.Core.ServiceKeys.Testers;
using WaveMP.Core.ServiceKeys.Values;
using WaveMP.Core.StreamingServices.Spotify;
using WaveMP.Core.StreamingServices.Tests.Fakes;
using WaveMP.Data.Entities;

namespace WaveMP.Core.StreamingServices.Tests.Spotify;

[TestFixture]
public class SpotifyAccountsClientTests
{
    private static readonly SpotifyApp _app = new(StreamingHarness.ClientId, StreamingHarness.ClientSecret);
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
    public async Task RefreshAsync_Issued_ReadsTheTokenAndWhenItExpires()
    {
        _harness.IssueTokens(expiresIn: 30);

        SpotifyTokenResult result = await Client().RefreshAsync(_app, "refresh");

        result.Status.Should().Be(SpotifyTokenStatus.Issued);
        result.AccessToken.Should().Be("access-1");
        result.ExpiresAt.Should().Be(_harness.Clock.GetUtcNow().AddSeconds(60));
        string basic = Convert.ToBase64String(
            Encoding.UTF8.GetBytes($"{StreamingHarness.ClientId}:{StreamingHarness.ClientSecret}"));
        _harness.Web.Requests.Single().Headers["Authorization"].Should().Be("Basic " + basic);
        _harness.Web.Requests.Single().Headers["User-Agent"].Should().StartWith("WaveMP/");
        _harness.TokenForms.Single().Should().Be("grant_type=refresh_token&refresh_token=refresh");
    }

    [TestCase(HttpStatusCode.BadRequest, SpotifyTokenStatus.Rejected)]
    [TestCase(HttpStatusCode.Unauthorized, SpotifyTokenStatus.Rejected)]
    [TestCase(HttpStatusCode.InternalServerError, SpotifyTokenStatus.Unavailable)]
    [TestCase(HttpStatusCode.TooManyRequests, SpotifyTokenStatus.Unavailable)]
    public async Task RefreshAsync_Refused_TellsWhetherToConnectAgain(
        HttpStatusCode status,
        SpotifyTokenStatus expected)
    {
        _harness.RefuseTokens(status);

        (await Client().RefreshAsync(_app, "refresh")).Status.Should().Be(expected);
    }

    [Test]
    public async Task RefreshAsync_AnswerWithoutToken_IsUnavailable()
    {
        _harness.Web.OnJson(StreamingHarness.TokenUrl, "{\"token_type\": \"Bearer\"}");

        (await Client().RefreshAsync(_app, "refresh")).Status.Should().Be(SpotifyTokenStatus.Unavailable);
    }

    [TestCase(HttpStatusCode.OK, ServiceKeyTestResult.Working)]
    [TestCase(HttpStatusCode.BadRequest, ServiceKeyTestResult.Rejected)]
    [TestCase(HttpStatusCode.ServiceUnavailable, ServiceKeyTestResult.Unavailable)]
    public async Task Tester_App_IsCheckedWithAToken(HttpStatusCode status, ServiceKeyTestResult expected)
    {
        if (status == HttpStatusCode.OK)
        {
            _harness.IssueTokens();
        }
        else
        {
            _harness.RefuseTokens(status);
        }

        IServiceKeyTester tester = _harness.Get<IEnumerable<IServiceKeyTester>>()
            .Single(candidate => candidate.Service == ExternalService.Spotify);
        ServiceKeyTestResult result = await tester.TestAsync(new ServiceKeyValues(
            new Dictionary<ServiceKeyField, string>
            {
                [ServiceKeyField.ClientId] = StreamingHarness.ClientId,
                [ServiceKeyField.ClientSecret] = StreamingHarness.ClientSecret,
            }));

        result.Should().Be(expected);
        _harness.TokenForms.Single().Should().Be("grant_type=client_credentials");
    }

    [Test]
    public void App_ToString_HidesTheSecret()
    {
        _app.ToString().Should().NotContain(StreamingHarness.ClientSecret);
    }

    private ISpotifyAccountsClient Client()
    {
        return _harness.Get<ISpotifyAccountsClient>();
    }
}
