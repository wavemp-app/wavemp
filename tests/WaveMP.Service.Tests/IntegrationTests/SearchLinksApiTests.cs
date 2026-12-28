using System.Net;
using System.Net.Http.Json;
using AwesomeAssertions;
using WaveMP.Service.Dtos;
using WaveMP.Service.Tests.IntegrationTests.Extensions;
using WaveMP.Testing.Files;
using WaveMP.Testing.Media;

namespace WaveMP.Service.Tests.IntegrationTests;

/// <summary>
/// "Search on ...": the settings of the services (admins only) and the search pages the server builds for songs,
/// albums and wanted songs, in the order of the settings, without the hidden services.
/// </summary>
[TestFixture]
[Category("Integration")]
public class SearchLinksApiTests
{
    private const string SettingsPath = "/api/v1/settings/search-services";
    private const string Artist = "Die Ärzte";
    private const string Album = "Rock & Roll #1";
    private const string Title = "Schrei nach \"Liebe\"";

    private TemporaryDirectory _media = null!;
    private WaveMpWebApplicationFactory _factory = null!;
    private HttpClient _anonymous = null!;
    private HttpClient _admin = null!;
    private HttpClient _listener = null!;
    private TrackDto _track = null!;
    private AlbumDto _album = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        _media = new TemporaryDirectory();
        await TestMediaGenerator.CreateAudioAsync(
            _media.Combine("Die Aerzte/Rock and Roll/Schrei.mp3"),
            AudioFormat.Mp3,
            new TestTags { Title = Title, Artist = Artist, Album = Album });
        _factory = new WaveMpWebApplicationFactory(
            "wavemp_tests_service_search_links",
            freshDatabase: true,
            mediaPath: _media.Path);
        _anonymous = _factory.CreateClient();
        _admin = await _factory.CreateAdminClientAsync();
        UserDto user = await _admin.CreateUserAsync(new { name = $"Listener {HttpClientExtensions.Unique()}" });
        _listener = _factory.CreateAuthorizedClient((await _anonymous.CreateSessionAsync(user.Id)).Token);
        HttpResponseMessage response = await _admin.PostAsync("/api/v1/scans", null);
        ScanDto queued = (await response.Content.ReadFromJsonAsync<ScanDto>(HttpClientExtensions.JsonOptions))!;
        (await _admin.WaitForScanAsync(queued.Id)).Status.Should().Be(JobRunStatusDto.Succeeded);
        _track = (await _admin.GetJsonAsync<PageDto<TrackDto>>("/api/v1/tracks?limit=10")).Items.Single();
        _album = (await _admin.GetJsonAsync<PageDto<AlbumDto>>("/api/v1/albums?limit=10")).Items.Single();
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

    [TearDown]
    public async Task TearDown()
    {
        await _admin.SendJsonAsync("PATCH", SettingsPath, """{ "services": [] }""");
    }

    [Test]
    public async Task GetSearchServiceSettings_OfANewInstallation_ShowEveryDefaultService()
    {
        SearchServiceSettingsDto settings = await _admin.GetJsonAsync<SearchServiceSettingsDto>(SettingsPath);

        settings.Services.Select(entry => entry.Service).Should().Equal(
            SearchServiceDto.YouTube,
            SearchServiceDto.YouTubeMusic,
            SearchServiceDto.AppleMusic,
            SearchServiceDto.AmazonMusic,
            SearchServiceDto.Spotify,
            SearchServiceDto.Deezer,
            SearchServiceDto.Tidal,
            SearchServiceDto.Qobuz,
            SearchServiceDto.Bandcamp,
            SearchServiceDto.MusicBrainz,
            SearchServiceDto.Discogs);
        settings.Services.Should().OnlyContain(
            entry => !entry.Hidden && entry.Name == null && entry.UrlTemplate == null);
    }

    [Test]
    public async Task GetTrackSearchLinks_Defaults_LinksEveryServiceWithTheEncodedArtistAndTitle()
    {
        SearchLinksDto links = await _listener.GetJsonAsync<SearchLinksDto>(
            $"/api/v1/tracks/{_track.Id}/search-links");

        links.Query.Should().Be($"{Artist} {Title}");
        links.Links.Should().HaveCount(11);
        links.Links[0].Should().BeEquivalentTo(new SearchLinkDto
        {
            Service = SearchServiceDto.YouTube,
            Url = "https://www.youtube.com/results?search_query=Die%20%C3%84rzte%20Schrei%20nach%20%22Liebe%22",
        });
        links.Links.Single(link => link.Service == SearchServiceDto.MusicBrainz).Url.Should().Contain("type=recording");
    }

    [Test]
    public async Task GetAlbumSearchLinks_Defaults_SearchTheAlbumByAlbumArtistAndTitle()
    {
        SearchLinksDto links = await _listener.GetJsonAsync<SearchLinksDto>(
            $"/api/v1/albums/{_album.Id}/search-links");

        links.Query.Should().Be($"{Artist} {Album}");
        links.Links.Single(link => link.Service == SearchServiceDto.Bandcamp).Url
            .Should().Be("https://bandcamp.com/search?q=Die%20%C3%84rzte%20Rock%20%26%20Roll%20%231");
        links.Links.Single(link => link.Service == SearchServiceDto.MusicBrainz).Url
            .Should().Contain("type=release_group");
    }

    [Test]
    public async Task UpdateSearchServiceSettings_HiddenOrderedAndOwnServices_ApplyToTheLinks()
    {
        HttpResponseMessage response = await _admin.SendJsonAsync(
            "PATCH",
            SettingsPath,
            """
            {
              "services": [
                { "service": "Custom", "name": " Record Shop ", "urlTemplate": "https://shop.example/find?q={query}",
                  "hidden": false },
                { "service": "Deezer", "hidden": false },
                { "service": "YouTube", "hidden": true }
              ]
            }
            """);
        SearchServiceSettingsDto settings = (await response.Content.ReadFromJsonAsync<SearchServiceSettingsDto>(
            HttpClientExtensions.JsonOptions))!;
        SearchLinksDto links = await _listener.GetJsonAsync<SearchLinksDto>(
            $"/api/v1/tracks/{_track.Id}/search-links");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        settings.Services.Should().HaveCount(12);
        settings.Services[0].Should().BeEquivalentTo(new SearchServiceEntryDto
        {
            Service = SearchServiceDto.Custom,
            Name = "Record Shop",
            UrlTemplate = "https://shop.example/find?q={query}",
            Hidden = false,
        });
        settings.Services[2].Should().BeEquivalentTo(
            new SearchServiceEntryDto { Service = SearchServiceDto.YouTube, Hidden = true });
        (await _admin.GetJsonAsync<SearchServiceSettingsDto>(SettingsPath)).Should().BeEquivalentTo(settings);
        SearchLinkDto[] first =
        [
            new SearchLinkDto
            {
                Service = SearchServiceDto.Custom,
                Name = "Record Shop",
                Url = "https://shop.example/find?q=Die%20%C3%84rzte%20Schrei%20nach%20%22Liebe%22",
            },
            new SearchLinkDto
            {
                Service = SearchServiceDto.Deezer,
                Url = "https://www.deezer.com/search/Die%20%C3%84rzte%20Schrei%20nach%20%22Liebe%22",
            },
        ];
        links.Links.Take(2).Should().BeEquivalentTo(first, options => options.WithStrictOrdering());
        links.Links.Should().HaveCount(11).And.NotContain(link => link.Service == SearchServiceDto.YouTube);
    }

    [Test]
    public async Task UpdateSearchServiceSettings_InvalidEntries_ReturnsCodesByFieldAndSavesNothing()
    {
        HttpResponseMessage response = await _admin.SendJsonAsync(
            "PATCH",
            SettingsPath,
            """
            {
              "services": [
                { "service": "Custom", "name": "", "urlTemplate": "https://shop.example/find", "hidden": false },
                { "service": "Spotify", "hidden": false },
                { "service": "Spotify", "hidden": true },
                { "service": "Custom", "name": "Ftp", "urlTemplate": "ftp://shop.example/{query}", "hidden": false }
              ]
            }
            """);

        IReadOnlyList<ValidationErrorDto> errors = await response.ShouldBeValidationProblemAsync();
        (string, ValidationErrorCodeDto)[] expected =
        [
            ("services[0].name", ValidationErrorCodeDto.Required),
            ("services[2].service", ValidationErrorCodeDto.Duplicate),
            ("services[0].urlTemplate", ValidationErrorCodeDto.QueryMissing),
            ("services[3].urlTemplate", ValidationErrorCodeDto.InvalidFormat),
        ];
        errors.Select(error => (error.Field, error.Code)).Should().BeEquivalentTo(expected);
        (await _admin.GetJsonAsync<SearchServiceSettingsDto>(SettingsPath)).Services
            .Should().HaveCount(11).And.OnlyContain(entry => !entry.Hidden);
    }

    [TestCase("", ValidationErrorCodeDto.Required, null)]
    [TestCase("https://shop.example/{query}/LONG", ValidationErrorCodeDto.MaxLength, 2048)]
    [TestCase("https://shop.example/\\n{query}", ValidationErrorCodeDto.Whitespace, null)]
    [TestCase("https://shop.example/\\u00A0{query}", ValidationErrorCodeDto.Whitespace, null)]
    [TestCase("https://shop.example/?q={query}\\u0000", ValidationErrorCodeDto.ControlCharacters, null)]
    [TestCase("https://shop.example/\\u200B{query}", ValidationErrorCodeDto.ControlCharacters, null)]
    [TestCase("https://shop.example/search", ValidationErrorCodeDto.QueryMissing, null)]
    [TestCase("http://{query}.evil.com/", ValidationErrorCodeDto.QueryInHost, null)]
    [TestCase("https://shop.example:{query}/", ValidationErrorCodeDto.QueryInHost, null)]
    [TestCase("https://user@shop.example/?q={query}", ValidationErrorCodeDto.InvalidFormat, null)]
    public async Task UpdateSearchServiceSettings_TemplateBreakingARule_ReturnsTheCodeOfTheRule(
        string template,
        ValidationErrorCodeDto code,
        int? max)
    {
        // The template is a JSON string: its escapes reach the server as a line break, a null character and so on.
        string json = template.Replace("LONG", new string('a', 2048), StringComparison.Ordinal);
        string body = $$"""
            { "services": [{ "service": "Custom", "name": "Shop", "urlTemplate": "{{json}}", "hidden": false }] }
            """;
        HttpResponseMessage response = await _admin.SendJsonAsync("PATCH", SettingsPath, body);

        IReadOnlyList<ValidationErrorDto> errors = await response.ShouldBeValidationProblemAsync();
        errors.Select(error => (error.Field, error.Code, error.Max))
            .Should().Equal(("services[0].urlTemplate", code, max));
    }

    [Test]
    public async Task UpdateSearchServiceSettings_EmptyEntryOrUnknownService_IsRejected()
    {
        HttpResponseMessage empty = await _admin.SendJsonAsync("PATCH", SettingsPath, """{ "services": [null] }""");
        HttpResponseMessage unknown = await _admin.SendJsonAsync(
            "PATCH",
            SettingsPath,
            """{ "services": [{ "service": "Napster", "hidden": false }] }""");

        (await empty.ShouldBeValidationProblemAsync()).Select(error => (error.Field, error.Code))
            .Should().Equal(("services[0]", ValidationErrorCodeDto.Required));
        unknown.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task GetSearchLinks_EveryServiceHidden_HasNoLinks()
    {
        string hidden = string.Join(
            ", ",
            Enum.GetNames<SearchServiceDto>()
                .Where(name => name != nameof(SearchServiceDto.Custom))
                .Select(name => $$"""{ "service": "{{name}}", "hidden": true }"""));
        (await _admin.SendJsonAsync("PATCH", SettingsPath, $$"""{ "services": [{{hidden}}] }"""))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        SearchLinksDto links = await _listener.GetJsonAsync<SearchLinksDto>(
            $"/api/v1/albums/{_album.Id}/search-links");

        links.Links.Should().BeEmpty();
    }

    [Test]
    public async Task GetWantedTrackSearchLinks_OfAnImportedSong_SearchesItsArtistAndTitle()
    {
        HttpResponseMessage imported = await _listener.PostAsJsonAsync(
            "/api/v1/me/playlist-imports",
            new
            {
                playlists = new[]
                {
                    new
                    {
                        name = "Wishes",
                        songs = new[] { new { title = "Missing / Song", artists = new[] { "AC/DC" } } },
                    },
                },
            });
        imported.StatusCode.Should().Be(HttpStatusCode.Created);
        WantedTrackDto wanted = (await _admin.GetJsonAsync<PageDto<WantedTrackDto>>(
            "/api/v1/wanted-tracks?q=Missing")).Items.Single();

        SearchLinksDto links = await _admin.GetJsonAsync<SearchLinksDto>(
            $"/api/v1/wanted-tracks/{wanted.Id}/search-links");

        links.Query.Should().Be("AC/DC Missing / Song");
        links.Links.Single(link => link.Service == SearchServiceDto.Bandcamp).Url
            .Should().Be("https://bandcamp.com/search?q=AC%2FDC%20Missing%20%2F%20Song");
        links.Links.Single(link => link.Service == SearchServiceDto.Spotify).Url
            .Should().Be("https://open.spotify.com/search/AC%20DC%20Missing%20Song");
        (await _listener.GetAsync($"/api/v1/wanted-tracks/{wanted.Id}/search-links"))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [TestCase("tracks", "track.not_found")]
    [TestCase("albums", "album.not_found")]
    [TestCase("wanted-tracks", "wanted.not_found")]
    public async Task GetSearchLinks_UnknownId_ReturnsNotFound(string resource, string code)
    {
        HttpResponseMessage response = await _admin.GetAsync($"/api/v1/{resource}/{Guid.NewGuid()}/search-links");

        await response.ShouldBeProblemAsync(HttpStatusCode.NotFound, code);
    }

    [TestCase("GET")]
    [TestCase("PATCH")]
    public async Task SearchServiceSettings_AsListener_ReturnsForbidden(string method)
    {
        HttpResponseMessage response = await _listener.SendJsonAsync(
            method,
            SettingsPath,
            method == "PATCH" ? """{ "services": [] }""" : null);

        await response.ShouldBeProblemAsync(HttpStatusCode.Forbidden, "auth.forbidden");
    }

    [Test]
    public async Task GetTrackSearchLinks_WithoutSession_ReturnsUnauthorized()
    {
        HttpResponseMessage response = await _anonymous.GetAsync($"/api/v1/tracks/{_track.Id}/search-links");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}
