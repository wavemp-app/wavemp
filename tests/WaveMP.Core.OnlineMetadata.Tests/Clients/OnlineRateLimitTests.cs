using System.Net;
using System.Net.Http.Headers;
using AwesomeAssertions;
using WaveMP.Core.OnlineMetadata.Clients;
using WaveMP.Core.OnlineMetadata.Tests.Fakes;

namespace WaveMP.Core.OnlineMetadata.Tests.Clients;

/// <summary>
/// How the requests to image sources respect their limits, against simulated services that answer like the official
/// APIs of Wikimedia, fanart.tv and the Cover Art Archive (403 for a refused client, 429 with and without
/// Retry-After, timeouts, a thumbnail), with simulated time. No request leaves the process.
/// </summary>
[TestFixture]
public class OnlineRateLimitTests
{
    private static readonly Uri _thumbnail =
        new("https://upload.wikimedia.org/wikipedia/commons/thumb/a/ab/Band.jpg/500px-Band.jpg");

    private static readonly Uri _commons = new("https://commons.wikimedia.org/w/api.php?action=query");
    private static readonly Uri _cover = new("https://covers.test/release/1/front-250");

    private OnlineClients _clients = null!;

    [SetUp]
    public void SetUp()
    {
        _clients = new OnlineClients();
    }

    [TearDown]
    public void TearDown()
    {
        _clients.Dispose();
    }

    [Test]
    public async Task DownloadAsync_Thumbnail_IsFoundWithTheUserAgentOfThePolicy()
    {
        byte[] jpeg = [0xFF, 0xD8, 0xFF, 0xE0];
        _clients.Handler.Respond(HttpStatusCode.OK, jpeg);

        OnlineResponse<byte[]> response = await _clients.Commons.DownloadAsync(_thumbnail);

        response.IsFound.Should().BeTrue();
        response.Value.Should().Equal(jpeg);
        StubHandler.RecordedRequest request = _clients.Handler.Requests.Should().ContainSingle().Subject;
        request.Url.Should().Be(_thumbnail.AbsoluteUri);

        // Name and version of the app and the public address of the project as contact, never a personal address.
        request.UserAgent.Should().MatchRegex(@"^WaveMP/[0-9][^\s]* \( https://github\.com/wavemp-app/wavemp \)$")
            .And.NotContain("@");
    }

    [Test]
    public async Task DownloadAsync_Forbidden_IsUnavailableAndDoesNotBlockTheHost()
    {
        _clients.Handler
            .Respond(HttpStatusCode.Forbidden, "Please comply with the User-Agent policy")
            .Respond(HttpStatusCode.OK, [0xFF, 0xD8, 0xFF]);

        OnlineResponse<byte[]> refused = await _clients.Commons.DownloadAsync(_thumbnail);
        OnlineResponse<byte[]> again = await _clients.Commons.DownloadAsync(_thumbnail);

        refused.Status.Should().Be(OnlineStatus.Unavailable);
        again.IsFound.Should().BeTrue();
        _clients.Handler.Requests.Should().HaveCount(2);
    }

    [Test]
    public async Task DownloadAsync_TooManyRequestsWithLongRetryAfter_IsRateLimitedUntilTheNamedTime()
    {
        _clients.Handler
            .Respond(HttpStatusCode.TooManyRequests, configure: RetryAfter(TimeSpan.FromSeconds(60)))
            .Respond(HttpStatusCode.OK, [0xFF, 0xD8, 0xFF]);

        OnlineResponse<byte[]> limited = await _clients.Commons.DownloadAsync(_thumbnail);
        _clients.Clock.Advance(TimeSpan.FromSeconds(59));
        OnlineResponse<byte[]> stillLimited = await _clients.Commons.DownloadAsync(_thumbnail);
        _clients.Clock.Advance(TimeSpan.FromSeconds(1));
        OnlineResponse<byte[]> later = await _clients.Commons.DownloadAsync(_thumbnail);

        limited.Status.Should().Be(OnlineStatus.RateLimited);
        stillLimited.Status.Should().Be(OnlineStatus.RateLimited);
        later.IsFound.Should().BeTrue();

        // The second request never left: asking before the named time would prolong the limit.
        _clients.Handler.Requests.Select(request => request.SentAt).Should().Equal(
            _clients.Handler.Requests[0].SentAt,
            _clients.Handler.Requests[0].SentAt + TimeSpan.FromSeconds(60));
        _clients.Clock.Delays.Should().BeEmpty();
    }

    [Test]
    public async Task DownloadAsync_TooManyRequestsWithShortRetryAfter_WaitsAndTriesAgain()
    {
        _clients.Handler
            .Respond(HttpStatusCode.TooManyRequests, configure: RetryAfter(TimeSpan.FromSeconds(8)))
            .Respond(HttpStatusCode.OK, [0xFF, 0xD8, 0xFF]);

        OnlineResponse<byte[]> response = await _clients.Commons.DownloadAsync(_thumbnail);

        response.IsFound.Should().BeTrue();
        _clients.Clock.Delays.Should().Equal(TimeSpan.FromSeconds(8));
    }

    [Test]
    public async Task DownloadAsync_TooManyRequestsWithoutRetryAfter_BacksOffAndDoublesTheWaitForEveryLimitInARow()
    {
        _clients.Handler.Respond(HttpStatusCode.TooManyRequests);

        OnlineResponse<byte[]> first = await _clients.Commons.DownloadAsync(_thumbnail);
        int sent = _clients.Handler.Requests.Count;
        _clients.Clock.Advance(_clients.Options.RateLimitWait);
        OnlineResponse<byte[]> second = await _clients.Commons.DownloadAsync(_thumbnail);
        _clients.Clock.Advance(_clients.Options.RateLimitWait);
        OnlineResponse<byte[]> blocked = await _clients.Commons.DownloadAsync(_thumbnail);

        first.Status.Should().Be(OnlineStatus.RateLimited);
        second.Status.Should().Be(OnlineStatus.RateLimited);
        blocked.Status.Should().Be(OnlineStatus.RateLimited);

        // Every attempt of one request waited at least the 5 seconds Wikimedia asks for between requests.
        sent.Should().Be(_clients.Options.MaxAttempts);
        _clients.Clock.Delays.Should().OnlyContain(delay => delay >= TimeSpan.FromSeconds(5));

        // After the second limit the host is blocked for twice the wait, so the third request never left.
        _clients.Handler.Requests.Should().HaveCount(2 * _clients.Options.MaxAttempts);
    }

    [Test]
    public async Task DownloadAsync_AnswerAfterALimit_EndsTheSeries()
    {
        _clients.Handler
            .Respond(HttpStatusCode.TooManyRequests, configure: RetryAfter(TimeSpan.FromSeconds(30)))
            .Respond(HttpStatusCode.OK, [0xFF, 0xD8, 0xFF])
            .Respond(HttpStatusCode.TooManyRequests);

        await _clients.Commons.DownloadAsync(_thumbnail);
        _clients.Clock.Advance(TimeSpan.FromSeconds(30));
        (await _clients.Commons.DownloadAsync(_thumbnail)).IsFound.Should().BeTrue();
        OnlineResponse<byte[]> limited = await _clients.Commons.DownloadAsync(_thumbnail);
        _clients.Clock.Advance(_clients.Options.RateLimitWait);
        await _clients.Commons.DownloadAsync(_thumbnail);

        limited.Status.Should().Be(OnlineStatus.RateLimited);

        // The series started anew with the shortest wait: one minute later the host is asked again.
        _clients.Handler.Requests.Should().HaveCount(2 + (2 * _clients.Options.MaxAttempts));
    }

    [Test]
    public async Task SendAsync_LimitOfOneHost_DoesNotBlockAnotherHost()
    {
        _clients.Handler
            .Respond(HttpStatusCode.TooManyRequests, configure: RetryAfter(TimeSpan.FromMinutes(5)))
            .Respond(HttpStatusCode.OK, """{ "query": { "pages": [] } }""");

        OnlineResponse<byte[]> thumbnail = await _clients.Commons.DownloadAsync(_thumbnail);
        OnlineResponse<IReadOnlyList<WikimediaImage>> images =
            await _clients.Commons.GetImagesAsync(["Band.jpg"], IWikimediaCommonsClient.PreviewWidth);

        thumbnail.Status.Should().Be(OnlineStatus.RateLimited);
        images.IsFound.Should().BeTrue();
        _clients.Handler.Requests.Select(request => new Uri(request.Url).Host).Should().Equal(
            "upload.wikimedia.org",
            _commons.Host);
    }

    [Test]
    public async Task DownloadAsync_Timeout_IsUnavailable()
    {
        _clients.Handler.Fail(new TaskCanceledException("The request timed out."));

        OnlineResponse<byte[]> response = await _clients.Commons.DownloadAsync(_thumbnail);

        response.Status.Should().Be(OnlineStatus.Unavailable);
    }

    [Test]
    public async Task GetFrontCoverAsync_TooManyRequestsWithLongRetryAfter_IsRateLimitedForTheAlbumSearchToo()
    {
        _clients.Handler.Respond(HttpStatusCode.TooManyRequests, configure: RetryAfter(TimeSpan.FromMinutes(2)));

        OnlineResponse<byte[]> cover =
            await _clients.Sender.GetAsync(_cover, queued: false, 1024, CancellationToken.None);
        OnlineResponse<byte[]> again =
            await _clients.Sender.GetAsync(_cover, queued: false, 1024, CancellationToken.None);

        cover.Status.Should().Be(OnlineStatus.RateLimited);
        again.Status.Should().Be(OnlineStatus.RateLimited);
        _clients.Handler.Requests.Should().ContainSingle();
    }

    [Test]
    public async Task GetAsync_MusicBrainzBusyEachTime_IsRateLimited()
    {
        _clients.Handler.Respond(HttpStatusCode.ServiceUnavailable);

        OnlineResponse<byte[]> response = await _clients.Sender.GetAsync(
            new Uri("https://musicbrainz.org/ws/2/release?query=x"),
            queued: true,
            1024,
            CancellationToken.None);

        response.Status.Should().Be(OnlineStatus.RateLimited);
    }

    [Test]
    public void Block_NamedWait_WinsUpToTheLongestWait()
    {
        SimulatedClock clock = new();
        OnlineRateLimits limits = new(clock);
        var wait = TimeSpan.FromMinutes(1);
        var max = TimeSpan.FromHours(1);

        limits.Block(_thumbnail, TimeSpan.FromSeconds(90), wait, max).Should().Be(TimeSpan.FromSeconds(90));
        limits.Block(_thumbnail, TimeSpan.FromDays(2), wait, max).Should().Be(max);
        limits.Block(_thumbnail, null, wait, max).Should().Be(TimeSpan.FromMinutes(4));
        limits.Remaining(_thumbnail).Should().Be(TimeSpan.FromMinutes(4));
        limits.Remaining(_commons).Should().BeNull();

        limits.Clear(_thumbnail);

        limits.Remaining(_thumbnail).Should().BeNull();
        limits.Block(_thumbnail, null, wait, max).Should().Be(wait);
    }

    private static Action<HttpResponseMessage> RetryAfter(TimeSpan wait)
    {
        return response => response.Headers.RetryAfter = new RetryConditionHeaderValue(wait);
    }
}
