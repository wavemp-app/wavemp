using System.Net;
using System.Net.Http.Headers;
using AwesomeAssertions;
using WaveMP.Core.OnlineMetadata.Clients;
using WaveMP.Core.OnlineMetadata.Tests.Fakes;

namespace WaveMP.Core.OnlineMetadata.Tests.Clients;

/// <summary>
/// The rest of the wait an answer of a limited host carries (<see cref="OnlineResponse{T}.RetryAfter"/>), which the
/// API sends to its clients as Retry-After. Runs against simulated services that answer like the official APIs of
/// MusicBrainz, the Cover Art Archive, Wikimedia and fanart.tv (429 and 503, with and without Retry-After), with
/// simulated time. No request leaves the process.
/// </summary>
[TestFixture]
public class OnlineRetryAfterTests
{
    private static readonly Uri _thumbnail =
        new("https://upload.wikimedia.org/wikipedia/commons/thumb/a/ab/Band.jpg/500px-Band.jpg");

    private static readonly Guid _artist = Guid.Parse("8f5c0b1e-5d63-4b84-9f6a-1d1fd6e4a4a1");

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

    [TestCase(HttpStatusCode.TooManyRequests)]
    [TestCase(HttpStatusCode.ServiceUnavailable)]
    public async Task DownloadAsync_LimitWithLongRetryAfter_CarriesTheRestOfTheNamedWait(HttpStatusCode status)
    {
        _clients.Handler.Respond(status, configure: RetryAfter(TimeSpan.FromSeconds(90)));

        OnlineResponse<byte[]> limited = await _clients.Commons.DownloadAsync(_thumbnail);
        _clients.Clock.Advance(TimeSpan.FromSeconds(30.5));
        OnlineResponse<byte[]> blocked = await _clients.Commons.DownloadAsync(_thumbnail);

        limited.Status.Should().Be(OnlineStatus.RateLimited);
        limited.RetryAfter.Should().Be(TimeSpan.FromSeconds(90));
        blocked.Status.Should().Be(OnlineStatus.RateLimited);
        blocked.RetryAfter.Should().Be(TimeSpan.FromSeconds(59.5));
        _clients.Handler.Requests.Should().ContainSingle();
    }

    [Test]
    public async Task DownloadAsync_LimitWithRetryAfterAsDate_CarriesTheWaitUntilThatTime()
    {
        DateTimeOffset until = _clients.Clock.GetUtcNow() + TimeSpan.FromMinutes(3);
        _clients.Handler.Respond(
            HttpStatusCode.TooManyRequests,
            configure: response => response.Headers.RetryAfter = new RetryConditionHeaderValue(until));

        OnlineResponse<byte[]> limited = await _clients.Commons.DownloadAsync(_thumbnail);

        limited.Status.Should().Be(OnlineStatus.RateLimited);
        limited.RetryAfter.Should().BeCloseTo(TimeSpan.FromMinutes(3), TimeSpan.FromSeconds(1));
    }

    [Test]
    public async Task DownloadAsync_TooManyRequestsWithoutRetryAfter_CarriesTheWaitOfTheBlock()
    {
        _clients.Handler.Respond(HttpStatusCode.TooManyRequests);
        TimeSpan wait = _clients.Options.RateLimitWait;

        OnlineResponse<byte[]> first = await _clients.Commons.DownloadAsync(_thumbnail);
        _clients.Clock.Advance(wait);
        OnlineResponse<byte[]> second = await _clients.Commons.DownloadAsync(_thumbnail);
        _clients.Clock.Advance(wait);
        OnlineResponse<byte[]> blocked = await _clients.Commons.DownloadAsync(_thumbnail);

        // Without a named wait the block doubles with every limit in a row; the answers say how long it lasts.
        first.RetryAfter.Should().Be(wait);
        second.RetryAfter.Should().Be(wait * 2);
        blocked.Status.Should().Be(OnlineStatus.RateLimited);
        blocked.RetryAfter.Should().Be(wait);
    }

    [Test]
    public async Task DownloadAsync_ServiceUnavailableWithoutRetryAfter_IsAnOutageWithoutWait()
    {
        _clients.Handler.Respond(HttpStatusCode.ServiceUnavailable);

        OnlineResponse<byte[]> response = await _clients.Commons.DownloadAsync(_thumbnail);

        response.Status.Should().Be(OnlineStatus.Unavailable);
        response.RetryAfter.Should().BeNull();
    }

    [Test]
    public async Task GetAsync_CoverArtArchiveLimitsLongerThanWaitedFor_CarriesTheNamedWait()
    {
        _clients.Handler.Respond(HttpStatusCode.TooManyRequests, configure: RetryAfter(TimeSpan.FromMinutes(2)));

        OnlineResponse<byte[]> cover = await _clients.CoverArtArchive.GetFrontCoverAsync(
            Guid.NewGuid(),
            CoverArtSize.Small);
        _clients.Clock.Advance(TimeSpan.FromSeconds(20));
        OnlineResponse<byte[]> again = await _clients.CoverArtArchive.GetFrontCoverAsync(
            Guid.NewGuid(),
            CoverArtSize.Large);

        cover.Status.Should().Be(OnlineStatus.RateLimited);
        cover.RetryAfter.Should().Be(TimeSpan.FromMinutes(2));
        again.RetryAfter.Should().Be(TimeSpan.FromSeconds(100));
        _clients.Handler.Requests.Should().ContainSingle();
    }

    [Test]
    public async Task SearchRecordingsAsync_MusicBrainzBusyEachTime_CarriesTheWaitThroughTheClient()
    {
        _clients.Handler.Respond(HttpStatusCode.ServiceUnavailable);

        OnlineResponse<IReadOnlyList<MusicBrainzRecording>> response =
            await _clients.MusicBrainz.SearchRecordingsAsync("recording:x");

        response.Status.Should().Be(OnlineStatus.RateLimited);
        response.RetryAfter.Should().Be(_clients.Options.RateLimitWait);
    }

    [Test]
    public async Task SearchReleasesAsync_MusicBrainzWithLongRetryAfter_CarriesTheNamedWait()
    {
        _clients.Handler.Respond(HttpStatusCode.ServiceUnavailable, configure: RetryAfter(TimeSpan.FromSeconds(45)));

        OnlineResponse<IReadOnlyList<MusicBrainzRelease>> response =
            await _clients.MusicBrainz.SearchReleasesAsync("release:x");

        response.Status.Should().Be(OnlineStatus.RateLimited);
        response.RetryAfter.Should().Be(TimeSpan.FromSeconds(45));
    }

    [Test]
    public async Task ArtistClients_LimitedHosts_CarryTheirWaits()
    {
        _clients.Handler.Respond(HttpStatusCode.TooManyRequests, configure: RetryAfter(TimeSpan.FromMinutes(4)));

        OnlineResponse<MusicBrainzArtistPage> search = await _clients.MusicBrainzArtists.SearchAsync("Band", 0, 10);
        OnlineResponse<MusicBrainzArtistDetails> artist = await _clients.MusicBrainzArtists.GetArtistAsync(_artist);
        OnlineResponse<IReadOnlyList<string>> files = await _clients.Wikidata.GetImageFileNamesAsync("Q42");
        OnlineResponse<IReadOnlyList<WikimediaImage>> images =
            await _clients.Commons.GetImagesAsync(["Band.jpg"], IWikimediaCommonsClient.PreviewWidth);
        OnlineResponse<IReadOnlyList<FanartTvPicture>> fanart =
            await _clients.FanartTv.GetArtistPicturesAsync(_artist, "key");

        OnlineResponse<object>[] all =
        [
            OnlineResponse<object>.Failed(search),
            OnlineResponse<object>.Failed(artist),
            OnlineResponse<object>.Failed(files),
            OnlineResponse<object>.Failed(images),
            OnlineResponse<object>.Failed(fanart),
        ];
        all.Should().AllSatisfy(response =>
        {
            response.Status.Should().Be(OnlineStatus.RateLimited);
            response.RetryAfter.Should().BeGreaterThan(TimeSpan.FromMinutes(3))
                .And.BeLessThanOrEqualTo(TimeSpan.FromMinutes(4));
        });
    }

    [Test]
    public void Failed_OtherAnswer_KeepsStatusAndWait()
    {
        var limited = OnlineResponse<byte[]>.RateLimited(TimeSpan.FromSeconds(12));

        var forwarded = OnlineResponse<string>.Failed(limited);

        forwarded.Status.Should().Be(OnlineStatus.RateLimited);
        forwarded.RetryAfter.Should().Be(TimeSpan.FromSeconds(12));
        forwarded.Value.Should().BeNull();
        OnlineResponse<string>.Failed(OnlineStatus.Unavailable).RetryAfter.Should().BeNull();
    }

    private static Action<HttpResponseMessage> RetryAfter(TimeSpan wait)
    {
        return response => response.Headers.RetryAfter = new RetryConditionHeaderValue(wait);
    }
}
