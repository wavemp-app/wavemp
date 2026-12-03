using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using AwesomeAssertions;
using WaveMP.Service.Dtos;
using WaveMP.Service.Tests.IntegrationTests.Extensions;
using WaveMP.Testing.Files;
using WaveMP.Testing.Http;
using WaveMP.Testing.Media;

namespace WaveMP.Service.Tests.IntegrationTests;

/// <summary>
/// The Retry-After header of the answers of the online lookup of artists while a service limits the requests,
/// against simulated MusicBrainz and Wikidata that answer like their official APIs (429 and 503, with and without
/// Retry-After). Every test asks a MusicBrainz mirror of its own, so the block of one host never reaches another test.
/// No request leaves the process.
/// </summary>
[TestFixture]
[Category("Integration")]
public class OnlineRetryAfterApiTests
{
    private TemporaryDirectory _media = null!;
    private WaveMpWebApplicationFactory _factory = null!;
    private HttpClient _admin = null!;
    private Guid _artistId;
    private int _mirrors;

    private SimulatedWebHandler Web => _factory.ArtistLookups;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        _media = new TemporaryDirectory();
        await TestMediaGenerator.CreateAudioAsync(
            _media.Combine("Limited Band/Demo/01.mp3"),
            AudioFormat.Mp3,
            new TestTags { Artist = "Limited Band", Album = "Demo", Title = "Limited Band 1" });
        _factory = new WaveMpWebApplicationFactory(
            "wavemp_tests_service_online_retry_after",
            freshDatabase: true,
            mediaPath: _media.Path);
        _admin = await _factory.CreateAdminClientAsync();
        await PatchAsync("/api/v1/settings/library", """{ "fileWatcherEnabled": false }""");
        HttpResponseMessage response = await _admin.PostAsync("/api/v1/scans", null);
        ScanDto queued = (await response.Content.ReadFromJsonAsync<ScanDto>(HttpClientExtensions.JsonOptions))!;
        (await _admin.WaitForScanAsync(queued.Id)).Status.Should().Be(JobRunStatusDto.Succeeded);
        await PatchAsync("/api/v1/settings/artist-pictures", """{ "onlineLookupEnabled": true }""");
        PageDto<ArtistDto> artists = await _admin.GetJsonAsync<PageDto<ArtistDto>>("/api/v1/artists?limit=100");
        _artistId = artists.Items.Single(artist => artist.Name == "Limited Band").Id;
    }

    [OneTimeTearDown]
    public async Task OneTimeTearDown()
    {
        _admin?.Dispose();
        await _factory.DeleteDatabaseAsync();
        await _factory.DisposeAsync();
        _media.Dispose();
    }

    [SetUp]
    public void SetUp()
    {
        Web.Reset();
    }

    [TestCase(HttpStatusCode.TooManyRequests)]
    [TestCase(HttpStatusCode.ServiceUnavailable)]
    public async Task ListArtistMusicBrainzMatches_LimitWithRetryAfter_SendsTheRestOfTheWait(HttpStatusCode status)
    {
        string mirror = await GivenMirrorAsync();
        Web.On(url => url.AbsoluteUri.StartsWith(mirror, StringComparison.Ordinal), _ => Limited(status, 90));

        HttpResponseMessage first = await _admin.GetAsync($"/api/v1/artists/{_artistId}/musicbrainz-matches");
        HttpResponseMessage again = await _admin.GetAsync($"/api/v1/artists/{_artistId}/musicbrainz-matches");

        await first.ShouldBeProblemAsync(HttpStatusCode.ServiceUnavailable, "artist.picture_lookup_rate_limited");
        await again.ShouldBeProblemAsync(HttpStatusCode.ServiceUnavailable, "artist.picture_lookup_rate_limited");
        RetryAfterSeconds(first).Should().Be(90);
        RetryAfterSeconds(again).Should().BeInRange(80, 90);

        // The second answer came from the block; MusicBrainz was asked once.
        Web.Requests.Should().ContainSingle();
    }

    [Test]
    public async Task ListArtistMusicBrainzMatches_MusicBrainzBusyWithoutRetryAfter_SendsTheWaitOfTheBlock()
    {
        string mirror = await GivenMirrorAsync();
        Web.On(
            url => url.AbsoluteUri.StartsWith(mirror, StringComparison.Ordinal),
            _ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));

        HttpResponseMessage response =
            await _admin.GetAsync($"/api/v1/artists/{_artistId}/musicbrainz-matches");

        // MusicBrainz limits with 503; after the last attempt its host is blocked for the shortest wait, one minute.
        await response.ShouldBeProblemAsync(HttpStatusCode.ServiceUnavailable, "artist.picture_lookup_rate_limited");
        RetryAfterSeconds(response).Should().Be(60);
    }

    [Test]
    public async Task ListArtistPictureCandidates_WikidataLimits_SendsItsWait()
    {
        string mirror = await GivenMirrorAsync();
        var musicBrainzId = Guid.NewGuid();
        Web.OnJson($"{mirror}/ws/2/artist/{musicBrainzId}?inc=url-rels", """
                { "relations": [
                  { "type": "wikidata", "url": { "resource": "https://www.wikidata.org/wiki/Q4242" } } ] }
                """)
            .On(url => url.Host == "www.wikidata.org", _ => Limited(HttpStatusCode.TooManyRequests, 300));

        HttpResponseMessage response = await _admin.GetAsync(
            $"/api/v1/artists/{_artistId}/online-picture-candidates?musicBrainzArtistId={musicBrainzId}");

        await response.ShouldBeProblemAsync(HttpStatusCode.ServiceUnavailable, "artist.picture_lookup_rate_limited");
        RetryAfterSeconds(response).Should().Be(300);
    }

    [Test]
    public async Task ListArtistMusicBrainzMatches_ServiceFailsWithoutLimit_SendsNoRetryAfter()
    {
        string mirror = await GivenMirrorAsync();
        Web.On(
            url => url.AbsoluteUri.StartsWith(mirror, StringComparison.Ordinal),
            _ => new HttpResponseMessage(HttpStatusCode.InternalServerError));

        HttpResponseMessage response =
            await _admin.GetAsync($"/api/v1/artists/{_artistId}/musicbrainz-matches");

        await response.ShouldBeProblemAsync(HttpStatusCode.BadGateway, "artist.picture_lookup_unavailable");
        response.Headers.RetryAfter.Should().BeNull();
    }

    /// <summary>
    /// A MusicBrainz mirror of its own for the test, asked without spacing.
    /// </summary>
    private async Task<string> GivenMirrorAsync()
    {
        string mirror = string.Create(
            CultureInfo.InvariantCulture,
            $"https://mirror-{Interlocked.Increment(ref _mirrors)}.musicbrainz.test");
        await PatchAsync(
            "/api/v1/settings/online-metadata",
            $$"""{ "musicBrainzUrl": "{{mirror}}", "musicBrainzRequestIntervalMilliseconds": 0 }""");
        return mirror;
    }

    private async Task PatchAsync(string path, string json)
    {
        HttpResponseMessage response = await _admin.SendJsonAsync("PATCH", path, json);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    private static HttpResponseMessage Limited(HttpStatusCode status, int seconds)
    {
        HttpResponseMessage response = new(status);
        response.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(seconds));
        return response;
    }

    private static long RetryAfterSeconds(HttpResponseMessage response)
    {
        response.Headers.RetryAfter.Should().NotBeNull("a limited answer names the wait");
        response.Headers.RetryAfter!.Date.Should().BeNull("the wait is sent in seconds");
        return (long)response.Headers.RetryAfter.Delta!.Value.TotalSeconds;
    }
}
