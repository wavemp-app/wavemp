using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using AwesomeAssertions;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using WaveMP.Core.OnlineMetadata.Clients;
using WaveMP.Core.Streaming.Signatures;
using WaveMP.Service.Dtos;
using WaveMP.Service.Tests.IntegrationTests.Extensions;
using WaveMP.Testing.Files;
using WaveMP.Testing.Http;
using WaveMP.Testing.Media;

namespace WaveMP.Service.Tests.IntegrationTests;

/// <summary>
/// The previews of the online lookup of artist pictures through the API, against simulated MusicBrainz, Wikidata and
/// Wikimedia Commons that answer like their official APIs: the server fetches the thumbnail once and re-encodes it,
/// the browser loads it through a short-lived signed URL, and the answers of the source (403, 404, a timeout, 429 with
/// Retry-After) become distinct codes. Every test uses a picture of its own, so no preview comes from the cache of
/// another test. No request leaves the process.
/// </summary>
[TestFixture]
[Category("Integration")]
public class ArtistPicturePreviewApiTests
{
    private const string MusicBrainz = "https://musicbrainz.org/ws/2/artist";
    private const string Marker = "WMP-SECRET-CAMERA-SERIAL";

    private TemporaryDirectory _media = null!;
    private WaveMpWebApplicationFactory _factory = null!;
    private HttpClient _anonymous = null!;
    private HttpClient _admin = null!;
    private Guid _artistId;
    private byte[] _jpeg = null!;
    private int _pictures;

    private SimulatedWebHandler Web => _factory.ArtistLookups;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        _media = new TemporaryDirectory();
        await TestMediaGenerator.CreateAudioAsync(
            _media.Combine("Preview Band/Demo/01.mp3"),
            AudioFormat.Mp3,
            new TestTags { Artist = "Preview Band", Album = "Demo", Title = "Preview Band 1" });
        using (TemporaryDirectory pictures = new())
        {
            await TestMediaGenerator.CreateImageAsync(pictures.Combine("band.jpg"), 800, 500);
            _jpeg = WithComment(await File.ReadAllBytesAsync(pictures.Combine("band.jpg")), Marker);
        }

        _factory = new WaveMpWebApplicationFactory(
            "wavemp_tests_service_artist_picture_previews",
            freshDatabase: true,
            mediaPath: _media.Path);
        _anonymous = _factory.CreateClient();
        _admin = await _factory.CreateAdminClientAsync();
        HttpResponseMessage settings = await _admin.SendJsonAsync(
            "PATCH",
            "/api/v1/settings/library",
            """{ "fileWatcherEnabled": false }""");
        settings.StatusCode.Should().Be(HttpStatusCode.OK, await settings.Content.ReadAsStringAsync());
        HttpResponseMessage response = await _admin.PostAsync("/api/v1/scans", null);
        ScanDto queued = (await response.Content.ReadFromJsonAsync<ScanDto>(HttpClientExtensions.JsonOptions))!;
        (await _admin.WaitForScanAsync(queued.Id)).Status.Should().Be(JobRunStatusDto.Succeeded);
        HttpResponseMessage lookup = await _admin.SendJsonAsync(
            "PATCH",
            "/api/v1/settings/artist-pictures",
            """{ "onlineLookupEnabled": true }""");
        lookup.StatusCode.Should().Be(HttpStatusCode.OK, await lookup.Content.ReadAsStringAsync());
        PageDto<ArtistDto> artists = await _admin.GetJsonAsync<PageDto<ArtistDto>>("/api/v1/artists?limit=100");
        _artistId = artists.Items.Single(artist => artist.Name == "Preview Band").Id;
    }

    [OneTimeTearDown]
    public async Task OneTimeTearDown()
    {
        _admin?.Dispose();
        _anonymous?.Dispose();
        await _factory.DeleteDatabaseAsync();
        await _factory.DisposeAsync();
        _media.Dispose();
    }

    [SetUp]
    public void SetUp()
    {
        Web.Reset();
    }

    [Test]
    [Order(1)]
    public async Task PreviewUrl_WithoutToken_DeliversTheThumbnailReEncodedWithoutItsMetadata()
    {
        Picture picture = await GivenPictureAsync(_ => Jpeg());

        HttpResponseMessage response = await _anonymous.GetAsync(picture.Candidate.PreviewUrl);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.Should().Be("image/webp");
        byte[] preview = await response.Content.ReadAsByteArrayAsync();
        Encoding.ASCII.GetString(preview, 0, 4).Should().Be("RIFF");
        Encoding.ASCII.GetString(preview, 8, 4).Should().Be("WEBP");
        Encoding.ASCII.GetString(preview).Should().NotContain(Marker);
        (await ImageSizeAsync(preview)).Should().Be((500, 313));

        // The thumbnail of the needed width, never the original, with the User-Agent the policy of Wikimedia asks
        // for; every request of the lookup carries it.
        Web.Requests.Where(request => request.Url.Host == "upload.wikimedia.org")
            .Should().ContainSingle().Which.Url.AbsoluteUri.Should().Be(picture.Thumbnail);
        Web.Requests.Should().Contain(request => request.Url.AbsoluteUri.Contains("iiurlwidth=500"));
        Web.Requests.Should().AllSatisfy(request => request.Headers["User-Agent"].Should().Be(OnlineUserAgent.Value));
    }

    [Test]
    [Order(2)]
    public async Task PreviewUrl_IsShortLivedAndBoundToTheCandidateAndTheSession()
    {
        Picture picture = await GivenPictureAsync(_ => Jpeg());
        Picture other = await GivenPictureAsync(_ => Jpeg());
        Uri url = new(new Uri("http://localhost"), picture.Candidate.PreviewUrl);
        Dictionary<string, Microsoft.Extensions.Primitives.StringValues> query = QueryHelpers.ParseQuery(url.Query);

        DateTimeOffset now = DateTimeOffset.UtcNow;
        picture.Candidate.PreviewUrlExpiresAt.Should().BeAfter(now + TimeSpan.FromMinutes(14))
            .And.BeBefore(now + TimeSpan.FromMinutes(16));
        query.Keys.Should().BeEquivalentTo("uid", "sid", "exp", "sig");

        // A changed signature, or the signature of one candidate on the address of another.
        string tampered = picture.Candidate.PreviewUrl.Replace(
            "sig=" + query["sig"],
            "sig=" + Flip(query["sig"]!),
            StringComparison.Ordinal);
        string swapped = other.Candidate.PreviewUrl.Split('?')[0] + url.Query;
        (await _anonymous.GetAsync(tampered)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await _anonymous.GetAsync(swapped)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await _anonymous.GetAsync(url.AbsolutePath)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        Web.Requests.Should().NotContain(request => request.Url.Host == "upload.wikimedia.org");

        // Correctly signed, but expired a minute ago; the same signature with a time in the future works.
        var user = Guid.Parse(query["uid"]!);
        var sid = Guid.Parse(query["sid"]!);
        string expired = SignedPath(picture, user, sid, now - TimeSpan.FromMinutes(1));
        string valid = SignedPath(picture, user, sid, now + TimeSpan.FromMinutes(5));
        (await _anonymous.GetAsync(expired)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await _anonymous.GetAsync(valid)).StatusCode.Should().Be(HttpStatusCode.OK);

        // The session ended: the address is worth nothing any more.
        HttpClient session = await _factory.CreateAdminClientAsync();
        Picture own = await GivenPictureAsync(_ => Jpeg(), session);
        (await session.DeleteAsync("/api/v1/sessions/current")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await _anonymous.GetAsync(own.Candidate.PreviewUrl)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        session.Dispose();

        // A valid signature of a listener without admin rights opens no candidate of the admin.
        UserDto listener = await _admin.CreateUserAsync(new { name = $"Listener {HttpClientExtensions.Unique()}" });
        using HttpClient anonymous = _factory.CreateClient();
        CreatedSessionDto listening = await anonymous.CreateSessionAsync(listener.Id);
        string foreign = SignedPath(picture, listener.Id, listening.Session.Id, now + TimeSpan.FromMinutes(5));
        (await _anonymous.GetAsync(foreign)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Test]
    [Order(3)]
    public async Task Preview_ConcurrentRequestsInSeveralSizes_FetchTheThumbnailOnce()
    {
        Picture picture = await GivenPictureAsync(_ =>
        {
            Thread.Sleep(300);
            return Jpeg();
        });
        string path = picture.Candidate.PreviewUrl.Split('?')[0];

        // What the dialog does: the crop (500 pixels) and the list (300 pixels, through the signed address).
        HttpResponseMessage[] answers = await Task.WhenAll(
            _admin.GetAsync(path + "?size=500"),
            _admin.GetAsync(path + "?size=300"),
            _anonymous.GetAsync(picture.Candidate.PreviewUrl));

        answers.Should().AllSatisfy(answer => answer.StatusCode.Should().Be(HttpStatusCode.OK));
        Web.Requests.Where(request => request.Url.Host == "upload.wikimedia.org").Should().ContainSingle();
    }

    [Test]
    [Order(4)]
    public async Task Preview_SourceRefusesTheRequest_IsUnavailable()
    {
        Picture picture = await GivenPictureAsync(_ => new HttpResponseMessage(HttpStatusCode.Forbidden)
        {
            Content = new StringContent("Please comply with the User-Agent policy"),
        });

        HttpResponseMessage response = await _anonymous.GetAsync(picture.Candidate.PreviewUrl);

        await response.ShouldBeProblemAsync(HttpStatusCode.BadGateway, "artist.picture_lookup_unavailable");
        _factory.Log.Entries.Should().Contain(entry => entry.Contains("refused the request (403)"));
    }

    [Test]
    [Order(5)]
    public async Task Preview_SourceDoesNotAnswerInTime_IsUnavailable()
    {
        Picture picture = await GivenPictureAsync(_ => throw new TaskCanceledException("The request timed out."));

        HttpResponseMessage response = await _admin.GetAsync(picture.Candidate.PreviewUrl);

        await response.ShouldBeProblemAsync(HttpStatusCode.BadGateway, "artist.picture_lookup_unavailable");
    }

    [Test]
    [Order(6)]
    public async Task Preview_SourceHasNoUsablePicture_IsNoPicture()
    {
        Picture gone = await GivenPictureAsync(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        Picture page = await GivenPictureAsync(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("<html><body>Not a picture</body></html>", Encoding.UTF8, "image/jpeg"),
        });

        HttpResponseMessage missing = await _admin.GetAsync(gone.Candidate.PreviewUrl);
        HttpResponseMessage html = await _admin.GetAsync(page.Candidate.PreviewUrl);

        await missing.ShouldBeProblemAsync(HttpStatusCode.NotFound, "artist.picture_lookup_no_picture");
        await html.ShouldBeProblemAsync(HttpStatusCode.NotFound, "artist.picture_lookup_no_picture");
    }

    [Test]
    [Order(100)]
    public async Task Preview_SourceLimitsTheRequests_IsRateLimitedAndNotAskedAgainBeforeTheNamedTime()
    {
        // Last of the fixture: the server keeps the limit of the picture server for the named time.
        Picture picture = await GivenPictureAsync(_ =>
        {
            HttpResponseMessage limited = new(HttpStatusCode.TooManyRequests);
            limited.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(120));
            return limited;
        });
        Picture next = await GivenPictureAsync(_ => Jpeg());

        HttpResponseMessage first = await _anonymous.GetAsync(picture.Candidate.PreviewUrl);
        HttpResponseMessage again = await _admin.GetAsync(picture.Candidate.PreviewUrl);
        HttpResponseMessage another = await _admin.GetAsync(next.Candidate.PreviewUrl);

        await first.ShouldBeProblemAsync(HttpStatusCode.ServiceUnavailable, "artist.picture_lookup_rate_limited");
        await again.ShouldBeProblemAsync(HttpStatusCode.ServiceUnavailable, "artist.picture_lookup_rate_limited");
        await another.ShouldBeProblemAsync(HttpStatusCode.ServiceUnavailable, "artist.picture_lookup_rate_limited");
        Web.Requests.Where(request => request.Url.Host == "upload.wikimedia.org").Should().ContainSingle();

        // The take-over asks the same picture server and gets the same answer without a request.
        HttpResponseMessage takeOver = await _admin.SendJsonAsync(
            "PUT",
            $"/api/v1/artists/{_artistId}/online-picture",
            $$"""{ "candidateId": "{{next.Candidate.Id}}" }""");
        await takeOver.ShouldBeProblemAsync(HttpStatusCode.ServiceUnavailable, "artist.picture_lookup_rate_limited");
        Web.Requests.Where(request => request.Url.Host == "upload.wikimedia.org").Should().ContainSingle();
    }

    /// <summary>
    /// A picture of its own on simulated Wikimedia Commons, for a MusicBrainz artist of its own, and its candidate.
    /// </summary>
    private async Task<Picture> GivenPictureAsync(
        Func<HttpRequestMessage, HttpResponseMessage> thumbnail,
        HttpClient? client = null)
    {
        int number = Interlocked.Increment(ref _pictures);
        var musicBrainzId = Guid.NewGuid();
        string item = string.Create(CultureInfo.InvariantCulture, $"Q{9000 + number}");
        string file = string.Create(CultureInfo.InvariantCulture, $"Preview_Band_{number}.jpg");
        string thumb = $"https://upload.wikimedia.org/wikipedia/commons/thumb/a/ab/{file}/500px-{file}";
        Web.OnJson($"{MusicBrainz}/{musicBrainzId}?inc=url-rels", $$"""
                { "relations": [
                  { "type": "wikidata", "url": { "resource": "https://www.wikidata.org/wiki/{{item}}" } } ] }
                """)
            .OnJson($"https://www.wikidata.org/w/api.php?action=wbgetentities&ids={item}&", $$"""
                { "entities": { "{{item}}": { "claims": { "P18": [ { "rank": "normal",
                  "mainsnak": { "snaktype": "value",
                    "datavalue": { "value": "{{file}}", "type": "string" } } } ] } } } }
                """)
            .On(
                url => url.Host == "commons.wikimedia.org"
                    && url.AbsoluteUri.Contains(Uri.EscapeDataString("File:" + file), StringComparison.Ordinal),
                request => Json(ImageInfo(
                    file,
                    request.RequestUri!.AbsoluteUri.Contains("iiurlwidth=1280", StringComparison.Ordinal)
                        ? thumb.Replace("/500px-", "/1280px-", StringComparison.Ordinal)
                        : thumb)))
            .On(url => url.Host == "upload.wikimedia.org" && url.AbsolutePath.EndsWith(file), thumbnail);

        PageDto<ArtistPictureCandidateDto> candidates =
            await (client ?? _admin).GetJsonAsync<PageDto<ArtistPictureCandidateDto>>(
                $"/api/v1/artists/{_artistId}/online-picture-candidates?musicBrainzArtistId={musicBrainzId}");
        return new Picture(candidates.Items.Should().ContainSingle().Subject, thumb);
    }

    private string SignedPath(Picture picture, Guid userId, Guid sessionId, DateTimeOffset expiresAt)
    {
        long seconds = expiresAt.ToUnixTimeSeconds();
        MediaUrlClaims claims = new(
            MediaResource.ArtistPictureCandidate,
            Guid.ParseExact(picture.Candidate.Id, "N"),
            userId,
            sessionId,
            DateTimeOffset.FromUnixTimeSeconds(seconds));
        string signature = _factory.Services.GetRequiredService<IMediaUrlSigner>().Sign(claims);
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{picture.Candidate.PreviewUrl.Split('?')[0]}?uid={userId:D}&sid={sessionId:D}"
            + $"&exp={seconds}&sig={signature}");
    }

    private HttpResponseMessage Jpeg()
    {
        ByteArrayContent body = new(_jpeg);
        body.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = body };
    }

    private static string ImageInfo(string file, string thumbnail)
    {
        return $$"""
            {
              "query": { "pages": [ { "title": "File:{{file}}", "imageinfo": [ {
                "thumburl": "{{thumbnail}}",
                "descriptionurl": "https://commons.wikimedia.org/wiki/File:{{file}}",
                "width": 1517, "height": 938, "mime": "image/jpeg",
                "extmetadata": { "LicenseShortName": { "value": "CC BY 3.0" } } } ] } ] }
            }
            """;
    }

    private static HttpResponseMessage Json(string json)
    {
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        };
    }

    /// <summary>
    /// The JPEG with a comment segment right after its start, like the metadata of a camera.
    /// </summary>
    private static byte[] WithComment(byte[] jpeg, string comment)
    {
        byte[] text = Encoding.ASCII.GetBytes(comment);
        int length = text.Length + 2;
        return [.. jpeg[..2], 0xFF, 0xFE, (byte)(length >> 8), (byte)length, .. text, .. jpeg[2..]];
    }

    private static string Flip(string signature)
    {
        char first = signature[0] == 'A' ? 'B' : 'A';
        return first + signature[1..];
    }

    private static async Task<(int Width, int Height)> ImageSizeAsync(byte[] picture)
    {
        using TemporaryDirectory folder = new();
        string path = folder.Combine("preview.webp");
        await File.WriteAllBytesAsync(path, picture);
        return await ImageProbe.GetSizeAsync(path);
    }

    private sealed record Picture(ArtistPictureCandidateDto Candidate, string Thumbnail);
}
