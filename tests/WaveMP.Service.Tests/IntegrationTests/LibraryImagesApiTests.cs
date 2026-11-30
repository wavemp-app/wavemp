using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using AwesomeAssertions;
using WaveMP.Service.Dtos;
using WaveMP.Service.Tests.IntegrationTests.Extensions;
using WaveMP.Testing.Files;
using WaveMP.Testing.Media;

namespace WaveMP.Service.Tests.IntegrationTests;

/// <summary>
/// Covers of albums and songs set by admins and pictures loaded from addresses, with synthetic media made by ffmpeg
/// and simulated web servers; no request leaves the process. Each test works on albums of its own; the file watcher is
/// off.
/// </summary>
[TestFixture]
[Category("Integration")]
public class LibraryImagesApiTests
{
    private const string DownloadsPath = "/api/v1/image-downloads";

    private TemporaryDirectory _media = null!;
    private WaveMpWebApplicationFactory _factory = null!;
    private HttpClient _anonymous = null!;
    private HttpClient _admin = null!;
    private HttpClient _listener = null!;
    private byte[] _png = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        _media = new TemporaryDirectory();
        await AudioAsync("Band/Own/01 One.mp3", "Band", "Own", "One");
        await AudioAsync("Band/Replaced/01 Two.mp3", "Band", "Replaced", "Two");
        await TestMediaGenerator.CreateImageAsync(_media.Combine("Band/Replaced/cover.png"), 80, 80);
        await AudioAsync("Shared/Best Of.mp3", "Band X", "Best Of", "Best Of");
        await AudioAsync("Shared/02 Hit.mp3", "Band Y", "Greatest Hits", "Hit");
        await AudioAsync("Band/Errors/01 Three.mp3", "Band", "Errors", "Three");
        using (TemporaryDirectory upload = new())
        {
            await TestMediaGenerator.CreateImageAsync(upload.Combine("upload.png"), 400, 300);
            _png = await File.ReadAllBytesAsync(upload.Combine("upload.png"));
        }

        _factory = new WaveMpWebApplicationFactory(
            "wavemp_tests_service_library_images",
            freshDatabase: true,
            mediaPath: _media.Path);
        _anonymous = _factory.CreateClient();
        _admin = await _factory.CreateAdminClientAsync();
        UserDto user = await _admin.CreateUserAsync(new { name = $"Listener {HttpClientExtensions.Unique()}" });
        _listener = _factory.CreateAuthorizedClient((await _anonymous.CreateSessionAsync(user.Id)).Token);

        HttpResponseMessage settings = await _admin.SendJsonAsync(
            "PATCH",
            "/api/v1/settings/library",
            """{ "fileWatcherEnabled": false }""");
        settings.StatusCode.Should().Be(HttpStatusCode.OK, await settings.Content.ReadAsStringAsync());
        HttpResponseMessage response = await _admin.PostAsync("/api/v1/scans", null);
        ScanDto queued = (await response.Content.ReadFromJsonAsync<ScanDto>(HttpClientExtensions.JsonOptions))!;
        (await _admin.WaitForScanAsync(queued.Id)).Status.Should().Be(JobRunStatusDto.Succeeded);
    }

    [OneTimeTearDown]
    public async Task OneTimeTearDown()
    {
        _listener?.Dispose();
        _admin?.Dispose();
        _anonymous?.Dispose();
        await _factory.DeleteDatabaseAsync();
        await _factory.DisposeAsync();
        _media.Dispose();
    }

    [SetUp]
    public void SetUp()
    {
        _factory.ImageDownloads.Reset();
    }

    private static IEnumerable<TestCaseData> CoverEndpoints()
    {
        yield return new TestCaseData($"/api/v1/albums/{Guid.NewGuid()}/cover").SetArgDisplayNames("SetAlbumCover");
        yield return new TestCaseData($"/api/v1/tracks/{Guid.NewGuid()}/cover").SetArgDisplayNames("SetTrackCover");
    }

    [TestCaseSource(nameof(CoverEndpoints))]
    public async Task CoverEndpoints_WithoutToken_ReturnUnauthorized(string path)
    {
        await (await _anonymous.PutAsync(path, Picture(_png)))
            .ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "auth.unauthorized");
    }

    [Test]
    public async Task CoverEndpoints_AsUser_ReturnForbiddenAndChangeNothing()
    {
        Guid album = await AlbumIdAsync("Own");
        Guid track = await TrackIdAsync("One");

        await (await _listener.PutAsync($"/api/v1/albums/{album}/cover", Picture(_png)))
            .ShouldBeProblemAsync(HttpStatusCode.Forbidden, "auth.forbidden");
        await (await _listener.PutAsync($"/api/v1/tracks/{track}/cover", Picture(_png)))
            .ShouldBeProblemAsync(HttpStatusCode.Forbidden, "auth.forbidden");

        Directory.EnumerateFiles(_media.Combine("Band/Own")).Select(Path.GetFileName)
            .Should().Equal("01 One.mp3");
    }

    [Test]
    public async Task SetAlbumCover_FolderOfItsOwn_WritesCoverJpgAnewAndShowsIt()
    {
        Guid album = await AlbumIdAsync("Own");

        LibraryCoverDto result = await SetCoverAsync($"/api/v1/albums/{album}/cover", _png);

        result.Storage.Should().Be(LibraryImageStorageDto.MediaFolder);
        byte[] written = await File.ReadAllBytesAsync(_media.Combine("Band/Own/cover.jpg"));
        written.Take(3).Should().Equal(0xFF, 0xD8, 0xFF);
        (await ImageProbe.GetSizeAsync(written)).Should().Be((400, 300));
        AlbumDto shown = await _admin.GetJsonAsync<AlbumDto>($"/api/v1/albums/{album}");
        shown.HasCover.Should().BeTrue();
        HttpResponseMessage cover = await _admin.GetAsync($"/api/v1/albums/{album}/cover");
        cover.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Test]
    public async Task SetAlbumCover_PictureInTheFolder_IsReplacedAndKeptInTheDataFolder()
    {
        Guid album = await AlbumIdAsync("Replaced");
        byte[] old = await File.ReadAllBytesAsync(_media.Combine("Band/Replaced/cover.png"));

        await SetCoverAsync($"/api/v1/albums/{album}/cover", _png);

        File.Exists(_media.Combine("Band/Replaced/cover.png")).Should().BeFalse();
        File.Exists(_media.Combine("Band/Replaced/cover.jpg")).Should().BeTrue();
        Directory.EnumerateFiles(
                Path.Combine(_factory.DataPath, "library-images", "replaced"),
                "cover.png",
                SearchOption.AllDirectories)
            .Select(File.ReadAllBytes)
            .Should().ContainEquivalentOf(old);
    }

    [Test]
    public async Task SetCovers_TwoAlbumsInOneFolderAndASongWithTheAlbumName_StayApart()
    {
        Guid best = await AlbumIdAsync("Best Of");
        Guid hits = await AlbumIdAsync("Greatest Hits");
        Guid song = await TrackIdAsync("Best Of");

        await SetCoverAsync($"/api/v1/albums/{best}/cover", _png);
        await SetCoverAsync($"/api/v1/albums/{hits}/cover", _png);
        await SetCoverAsync($"/api/v1/tracks/{song}/cover", _png);

        Directory.EnumerateFiles(_media.Combine("Shared"), "*.jpg").Select(Path.GetFileName)
            .Should().BeEquivalentTo("Best Of.album.jpg", "Greatest Hits.album.jpg", "Best Of.jpg");
    }

    [Test]
    public async Task SetCover_InvalidRequests_ReturnTheirCodesAndChangeNothing()
    {
        Guid album = await AlbumIdAsync("Errors");
        string path = $"/api/v1/albums/{album}/cover";

        await (await _admin.PutAsync(path, Picture("no picture"u8.ToArray())))
            .ShouldBeProblemAsync(HttpStatusCode.UnsupportedMediaType, "cover.unsupported_format");
        await (await _admin.PutAsync(path, Picture(_png[..60])))
            .ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity, "cover.unreadable");
        await (await _admin.PutAsync(path, Picture(new byte[(10 * 1024 * 1024) + 1])))
            .ShouldBeProblemAsync(HttpStatusCode.RequestEntityTooLarge, "cover.too_large");
        await (await _admin.PutAsync($"/api/v1/albums/{Guid.NewGuid()}/cover", Picture(_png)))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "album.not_found");
        await (await _admin.PutAsync($"/api/v1/tracks/{Guid.NewGuid()}/cover", Picture(_png)))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "track.not_found");

        Directory.EnumerateFiles(_media.Combine("Band/Errors")).Select(Path.GetFileName)
            .Should().Equal("01 Three.mp3");
    }

    [Test]
    public async Task CreateImageDownload_AsAdmin_ReturnsThePictureOfTheAddress()
    {
        _factory.ImageDownloads.On("http://192.168.1.20/cover.png", _png, "image/png");

        HttpResponseMessage response = await _admin.PostAsJsonAsync(
            DownloadsPath,
            new { url = "http://192.168.1.20/cover.png" });

        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        response.Content.Headers.ContentType!.MediaType.Should().Be("image/png");
        (await response.Content.ReadAsByteArrayAsync()).Should().Equal(_png);
    }

    [Test]
    public async Task CreateImageDownload_AsUser_OnlyForAnOwnPlaylist()
    {
        _factory.ImageDownloads.On("https://example.org/", _png, "image/png");
        HttpResponseMessage created = await _listener.PostAsJsonAsync(
            "/api/v1/me/playlists",
            new { name = $"Pictures {HttpClientExtensions.Unique()}" });
        PlaylistDto playlist =
            (await created.Content.ReadFromJsonAsync<PlaylistDto>(HttpClientExtensions.JsonOptions))!;
        HttpResponseMessage adminPlaylist = await _admin.PostAsJsonAsync(
            "/api/v1/me/playlists",
            new { name = $"Admin {HttpClientExtensions.Unique()}" });
        PlaylistDto other =
            (await adminPlaylist.Content.ReadFromJsonAsync<PlaylistDto>(HttpClientExtensions.JsonOptions))!;

        await (await _listener.PostAsJsonAsync(DownloadsPath, new { url = "https://example.org/a.png" }))
            .ShouldBeProblemAsync(HttpStatusCode.Forbidden, "auth.forbidden");
        await (await _listener.PostAsJsonAsync(
                DownloadsPath,
                new { url = "https://example.org/a.png", playlistId = other.Id }))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "playlist.not_found");
        HttpResponseMessage own = await _listener.PostAsJsonAsync(
            DownloadsPath,
            new { url = "https://example.org/a.png", playlistId = playlist.Id });

        own.StatusCode.Should().Be(HttpStatusCode.OK);
        _factory.ImageDownloads.Requests.Should().ContainSingle();
        await (await _anonymous.PostAsJsonAsync(DownloadsPath, new { url = "https://example.org/a.png" }))
            .ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "auth.unauthorized");
    }

    [Test]
    public async Task CreateImageDownload_EveryFailure_LooksTheSame()
    {
        _factory.ImageDownloads.On("http://a.test/html", "<html>login</html>"u8.ToArray(), "text/html");
        _factory.ImageDownloads.On("http://a.test/broken", _png[..60], "image/png");
        _factory.ImageDownloads.On(
            "http://a.test/error",
            _png,
            "image/png",
            HttpStatusCode.InternalServerError);
        _factory.ImageDownloads.On(
            url => url.AbsoluteUri.StartsWith("http://a.test/loop", StringComparison.Ordinal),
            request =>
            {
                HttpResponseMessage redirect = new(HttpStatusCode.Found);
                redirect.Headers.Location = new Uri(request.RequestUri + "x");
                return redirect;
            });
        _factory.ImageDownloads.On(
            url => url.Host == "10.0.0.9",
            _ => throw new HttpRequestException("Connection refused"));
        string[] addresses =
        [
            "http://a.test/missing",
            "http://a.test/html",
            "http://a.test/broken",
            "http://a.test/error",
            "http://a.test/loop",
            "http://10.0.0.9/cover.png",
            "ftp://a.test/cover.png",
            "file:///etc/passwd",
            "not an address",
        ];

        List<string> bodies = [];
        foreach (string address in addresses)
        {
            HttpResponseMessage response = await _admin.PostAsJsonAsync(DownloadsPath, new { url = address });
            response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, address);
            ProblemDetailsBody body = (await response.Content.ReadFromJsonAsync<ProblemDetailsBody>(
                HttpClientExtensions.JsonOptions))!;
            body.Code.Should().Be("image.not_loaded", address);
            bodies.Add($"{body.Status}|{body.Title}|{body.Detail}|{body.Code}");
        }

        bodies.Distinct().Should().ContainSingle("no failure tells more than another");
        _factory.ImageDownloads.Requests.Should().NotContain(request => request.Url.Scheme != "http");
    }

    [Test]
    public async Task CreateImageDownload_InvalidRequest_ReturnsValidationProblem()
    {
        (await (await _admin.PostAsJsonAsync(DownloadsPath, new { })).ShouldBeValidationProblemAsync())
            .Select(error => (error.Field, error.Code)).Should().Equal(("url", ValidationErrorCodeDto.Required));
        (await (await _admin.PostAsJsonAsync(DownloadsPath, new { url = "http://a.test/" + new string('a', 2048) }))
                .ShouldBeValidationProblemAsync())
            .Select(error => (error.Field, error.Code)).Should().Equal(("url", ValidationErrorCodeDto.MaxLength));
    }

    private async Task<LibraryCoverDto> SetCoverAsync(string path, byte[] picture)
    {
        HttpResponseMessage response = await _admin.PutAsync(path, Picture(picture));
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<LibraryCoverDto>(HttpClientExtensions.JsonOptions))!;
    }

    private async Task<Guid> AlbumIdAsync(string title)
    {
        PageDto<AlbumDto> albums = await _admin.GetJsonAsync<PageDto<AlbumDto>>("/api/v1/albums?limit=100");
        return albums.Items.Single(album => album.Title == title).Id;
    }

    private async Task<Guid> TrackIdAsync(string title)
    {
        PageDto<TrackDto> tracks = await _admin.GetJsonAsync<PageDto<TrackDto>>("/api/v1/tracks?limit=100");
        return tracks.Items.Single(track => track.Title == title).Id;
    }

    private static ByteArrayContent Picture(byte[] content)
    {
        ByteArrayContent body = new(content);
        body.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        return body;
    }

    private Task AudioAsync(string path, string artist, string album, string title)
    {
        return TestMediaGenerator.CreateAudioAsync(
            _media.Combine(path),
            AudioFormat.Mp3,
            new TestTags { Artist = artist, AlbumArtist = artist, Album = album, Title = title });
    }

    private sealed record ProblemDetailsBody(int Status, string? Title, string? Detail, string? Code);
}
