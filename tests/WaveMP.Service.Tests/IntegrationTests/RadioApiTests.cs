using System.Net;
using System.Net.Http.Json;
using AwesomeAssertions;
using WaveMP.Service.Dtos;
using WaveMP.Service.Tests.IntegrationTests.Extensions;
using WaveMP.Testing.Files;
using WaveMP.Testing.Media;

namespace WaveMP.Service.Tests.IntegrationTests;

/// <summary>
/// The radios and the skips through the API, with a small library of synthetic media: three artists, two genres, a
/// mood and a music video without audio file.
/// </summary>
[TestFixture]
[Category("Integration")]
public class RadioApiTests
{
    private const string Path = "/api/v1/me/radio/next";
    private const string Stations = "/api/v1/me/radio/stations";
    private const string Skips = "/api/v1/me/skips";

    /// <summary>
    /// Selections of the artist radio whose first songs are counted.
    /// </summary>
    private const int ArtistRadioRuns = 80;

    private TemporaryDirectory _media = null!;
    private WaveMpWebApplicationFactory _factory = null!;
    private HttpClient _anonymous = null!;
    private HttpClient _admin = null!;
    private IReadOnlyList<TrackDto> _tracks = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        _media = new TemporaryDirectory();
        (string Path, string Title, string Artist, string Genre, string? Mood)[] songs =
        [
            ("Alpha/First Album/01 - One.mp3", "One", "Alpha", "Rock", "Calm"),
            ("Alpha/First Album/02 - Two.mp3", "Two", "Alpha", "Rock", null),
            ("Alpha/First Album/03 - Three.mp3", "Three", "Alpha", "Rock", null),
            ("Alpha/Second Album/01 - Four.mp3", "Four", "Alpha", "Rock", null),
            ("Beta/Beta Album/01 - Neighbor.mp3", "Neighbor", "Beta", "Rock", "Calm"),
            ("Beta/Beta Album/02 - Old Neighbor.mp3", "Old Neighbor", "Beta", "Rock", null),
            ("Gamma/Gamma Album/01 - Stranger.mp3", "Stranger", "Gamma", "Jazz", null),
            ("Gamma/Gamma Album/02 - Other Stranger.mp3", "Other Stranger", "Gamma", "Jazz", null),
        ];
        foreach ((string path, string title, string artist, string genre, string? mood) in songs)
        {
            await TestMediaGenerator.CreateAudioAsync(
                _media.Combine(path),
                AudioFormat.Mp3,
                new TestTags { Title = title, Artist = artist, Genre = genre, Mood = mood, Date = "2001" });
        }

        await TestMediaGenerator.CreateVideoAsync(
            _media.Combine("Alpha/Clip.mp4"),
            VideoFormat.Mp4,
            160,
            120,
            new TestTags { Title = "Clip", Artist = "Alpha", Genre = "Rock", Date = "2001" });

        _factory = new WaveMpWebApplicationFactory(
            "wavemp_tests_service_radio",
            freshDatabase: true,
            mediaPath: _media.Path);
        _anonymous = _factory.CreateClient();
        _admin = await _factory.CreateAdminClientAsync();

        HttpResponseMessage response = await _admin.PostAsync("/api/v1/scans", null);
        ScanDto queued = (await response.Content.ReadFromJsonAsync<ScanDto>(HttpClientExtensions.JsonOptions))!;
        ScanDto scan = await _admin.WaitForScanAsync(queued.Id);
        scan.Status.Should().Be(JobRunStatusDto.Succeeded);

        _tracks = (await _admin.GetJsonAsync<PageDto<TrackDto>>("/api/v1/tracks?limit=100")).Items;
        _tracks.Should().HaveCount(9);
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

    [Test]
    public async Task Radio_WithoutToken_ReturnsUnauthorized()
    {
        HttpResponseMessage next = await _anonymous.PostAsJsonAsync(Path, Request("Personal"));
        HttpResponseMessage stations = await _anonymous.GetAsync(Stations);
        HttpResponseMessage skip = await _anonymous.PostAsJsonAsync(Skips, new { trackId = Track("One").Id });

        await next.ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "auth.unauthorized");
        await stations.ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "auth.unauthorized");
        await skip.ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "auth.unauthorized");
    }

    [Test]
    public async Task SelectMyRadioTracks_PersonalRadioOfANewProfile_PlaysTheLibraryWithSignedStreams()
    {
        using HttpClient client = await CreateProfileAsync();

        RadioResultDto result = await SelectAsync(client, Request("Personal", count: 20));

        result.Items.Select(item => item.Track.Title).Should().BeEquivalentTo(
            ["One", "Two", "Three", "Four", "Neighbor", "Old Neighbor", "Stranger", "Other Stranger", "Clip"]);
        RadioTrackDto one = result.Items.Single(item => item.Track.Title == "One");
        one.Playback.TrackId.Should().Be(one.Track.Id);
        one.Playback.StreamUrl.Should().StartWith($"/api/v1/tracks/{one.Track.Id}/stream?").And.Contain("sig=");

        using HttpClient player = _factory.CreateClient();
        (await player.GetAsync(one.Playback.StreamUrl)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Test]
    public async Task SelectMyRadioTracks_PlayedExcludedAndThumbsDown_AreNeverChosen()
    {
        using HttpClient client = await CreateProfileAsync();
        (await client.PutAsync($"/api/v1/me/dislikes/tracks/{Track("Four").Id}", null))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        RadioResultDto result = await SelectAsync(
            client,
            Request("Personal", played: ["One", "Two"], skipped: ["Two"], excluded: ["Clip"], count: 20));

        result.Items.Select(item => item.Track.Title).Should().BeEquivalentTo(
            ["Three", "Neighbor", "Old Neighbor", "Stranger", "Other Stranger"]);
    }

    [Test]
    public async Task SelectMyRadioTracks_VideoOnlySwitchedOff_LeavesOutSongsWithAMusicVideoOnly()
    {
        using HttpClient client = await CreateProfileAsync();
        (await client.PatchAsJsonAsync("/api/v1/me/settings", new { autoplay = new { includeVideoOnly = false } }))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        RadioResultDto result = await SelectAsync(client, Request("Personal", count: 20));

        result.Items.Should().HaveCount(8).And.NotContain(item => item.Track.Title == "Clip");
    }

    [Test]
    public async Task SelectMyRadioTracks_GenreAndMoodRadio_PlayOnlyTheirSongs()
    {
        using HttpClient client = await CreateProfileAsync();
        RadioStationsDto stations = await client.GetJsonAsync<RadioStationsDto>(Stations);
        Guid jazz = stations.Genres.Single(genre => genre.Name == "Jazz").Id;
        Guid calm = stations.Moods.Single(mood => mood.Name == "Calm").Id;

        RadioResultDto jazzRadio = await SelectAsync(client, Request("Genre", jazz, count: 20));
        RadioResultDto calmRadio = await SelectAsync(client, Request("Mood", calm, count: 20));

        jazzRadio.Items.Select(item => item.Track.Title).Should().BeEquivalentTo(["Stranger", "Other Stranger"]);
        calmRadio.Items.Select(item => item.Track.Title).Should().BeEquivalentTo(["One", "Neighbor"]);
    }

    [Test]
    public async Task SelectMyRadioTracks_ArtistRadio_StartsWithTheArtistMostOften()
    {
        using HttpClient client = await CreateProfileAsync();
        Guid gamma = Track("Stranger").Artist!.Id;

        // The radio draws at random: a song of Gamma comes first about two times in three, so a single selection
        // proves nothing (two songs without Gamma came in about one selection in fifteen). Over many selections Gamma
        // has to come first more often than any other artist; the chance that it does not is below 1 in 100,000.
        Dictionary<string, int> firsts = [];
        for (int run = 0; run < ArtistRadioRuns; run++)
        {
            RadioResultDto result = await SelectAsync(client, Request("Artist", gamma, count: 2));
            result.Items.Should().HaveCount(2);
            string artist = result.Items[0].Track.Artist!.Name;
            firsts[artist] = firsts.GetValueOrDefault(artist) + 1;
        }

        int othersMost = firsts
            .Where(entry => entry.Key != "Gamma")
            .Select(entry => entry.Value)
            .DefaultIfEmpty()
            .Max();
        firsts.GetValueOrDefault("Gamma").Should().BeGreaterThan(othersMost, string.Join(", ", firsts));
    }

    [Test]
    public async Task SelectMyRadioTracks_AlbumAndSongRadio_NeverPlayTheirAlbumOrSongNorAFarGenre()
    {
        using HttpClient client = await CreateProfileAsync();
        TrackDto one = Track("One");

        RadioResultDto album = await SelectAsync(client, Request("Album", one.Album!.Id, count: 20));
        RadioResultDto song = await SelectAsync(client, Request("Track", one.Id, count: 20));

        // Jazz is far from rock: the songs of Gamma never come.
        album.Items.Select(item => item.Track.Title)
            .Should().BeEquivalentTo(["Four", "Neighbor", "Old Neighbor", "Clip"]);
        song.Items.Select(item => item.Track.Title)
            .Should().BeEquivalentTo(["Two", "Three", "Four", "Neighbor", "Old Neighbor", "Clip"]);
        album.Items.Where(item => item.Track.Artist!.Name == "Alpha")
            .Should().OnlyContain(item => item.Reason == RadioReasonDto.SameArtist
                || item.Reason == RadioReasonDto.Discovery);
        album.Items.Where(item => item.Track.Artist!.Name == "Beta")
            .Should().OnlyContain(item => item.Reason == RadioReasonDto.SameGenre
                || item.Reason == RadioReasonDto.Discovery);
    }

    [Test]
    public async Task SelectMyRadioTracks_GenreRadio_NamesTheGenreAsReason()
    {
        using HttpClient client = await CreateProfileAsync();
        RadioStationsDto stations = await client.GetJsonAsync<RadioStationsDto>(Stations);
        Guid jazz = stations.Genres.Single(genre => genre.Name == "Jazz").Id;

        HttpResponseMessage response = await client.PostAsJsonAsync(Path, Request("Genre", jazz, count: 20));
        string json = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK, json);
        json.Should().MatchRegex("\"reason\":\"(SameGenre|Discovery)\"");
    }

    [Test]
    public async Task SelectMyRadioTracks_UnknownSeed_ReturnsNotFound()
    {
        using HttpClient client = await CreateProfileAsync();

        HttpResponseMessage response = await client.PostAsJsonAsync(Path, Request("Artist", Guid.NewGuid()));

        await response.ShouldBeProblemAsync(HttpStatusCode.NotFound, "radio.seed_not_found");
    }

    private static IEnumerable<TestCaseData> InvalidRequests()
    {
        yield return new TestCaseData(
                "{\"station\":{\"kind\":\"Artist\"},\"audioFormats\":[\"Mp3\"]}",
                "station.seedId",
                ValidationErrorCodeDto.Required)
            .SetArgDisplayNames("MissingSeed");
        yield return new TestCaseData("{\"audioFormats\":[\"Mp3\"]}", "station", ValidationErrorCodeDto.Required)
            .SetArgDisplayNames("MissingStation");
        yield return new TestCaseData(
                "{\"station\":{\"kind\":\"Personal\"}}",
                "audioFormats",
                ValidationErrorCodeDto.Required)
            .SetArgDisplayNames("MissingFormats");
        yield return new TestCaseData(
                "{\"station\":{\"kind\":\"Personal\"},\"audioFormats\":[\"Mp3\"],\"count\":101}",
                "count",
                ValidationErrorCodeDto.OutOfRange)
            .SetArgDisplayNames("CountTooHigh");
        yield return new TestCaseData(
                "{\"station\":{\"kind\":\"Personal\"},\"audioFormats\":[\"Mp3\"],\"playedTrackIds\":["
                    + $"{string.Join(',', Enumerable.Repeat($"\"{Guid.Empty}\"", 501))}]}}",
                "playedTrackIds",
                ValidationErrorCodeDto.MaxItems)
            .SetArgDisplayNames("TooManyPlayed");
    }

    [TestCaseSource(nameof(InvalidRequests))]
    public async Task SelectMyRadioTracks_InvalidRequest_ReturnsTheCode(
        string json,
        string field,
        ValidationErrorCodeDto code)
    {
        using HttpClient client = await CreateProfileAsync();
        using StringContent body = new(json, System.Text.Encoding.UTF8, "application/json");

        HttpResponseMessage response = await client.PostAsync(Path, body);

        IReadOnlyList<ValidationErrorDto> errors = await response.ShouldBeValidationProblemAsync();
        errors.Should().Contain(error => error.Field == field && error.Code == code);
    }

    [Test]
    public async Task ListMyRadioStations_ProfileWithPlays_ListsWhatItHearsFirst()
    {
        using HttpClient client = await CreateProfileAsync();
        foreach (string title in new[] { "Stranger", "Other Stranger", "Stranger" })
        {
            (await client.PostAsJsonAsync("/api/v1/me/history", new { trackId = Track(title).Id }))
                .StatusCode.Should().Be(HttpStatusCode.Created);
        }

        HttpResponseMessage response = await client.GetAsync(Stations);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        RadioStationsDto stations =
            (await response.Content.ReadFromJsonAsync<RadioStationsDto>(HttpClientExtensions.JsonOptions))!;

        stations.Genres.Select(genre => genre.Name).Should().Equal("Jazz", "Rock");
        stations.Genres.Should().OnlyContain(genre => genre.Kind == RadioStationKindDto.Genre);
        stations.Genres[1].TrackCount.Should().Be(7);
        stations.Artists.Select(artist => artist.Name).Should().Equal("Gamma", "Alpha", "Beta");
        stations.Moods.Should().ContainSingle().Which.Name.Should().Be("Calm");
    }

    [Test]
    public async Task CreateMySkip_Song_RecordsIt()
    {
        using HttpClient client = await CreateProfileAsync();

        HttpResponseMessage now = await client.PostAsJsonAsync(Skips, new { trackId = Track("One").Id });
        HttpResponseMessage earlier = await client.PostAsJsonAsync(
            Skips,
            new { trackId = Track("Two").Id, skippedAt = DateTimeOffset.UtcNow.AddMinutes(-3) });

        now.StatusCode.Should().Be(HttpStatusCode.NoContent);
        earlier.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task CreateMySkip_UnknownSong_ReturnsNotFound()
    {
        using HttpClient client = await CreateProfileAsync();

        HttpResponseMessage response = await client.PostAsJsonAsync(Skips, new { trackId = Guid.NewGuid() });

        await response.ShouldBeProblemAsync(HttpStatusCode.NotFound, "track.not_found");
    }

    [Test]
    public async Task CreateMySkip_TimeInTheFuture_ReturnsTheCode()
    {
        using HttpClient client = await CreateProfileAsync();

        HttpResponseMessage response = await client.PostAsJsonAsync(
            Skips,
            new { trackId = Track("One").Id, skippedAt = DateTimeOffset.UtcNow.AddHours(1) });

        IReadOnlyList<ValidationErrorDto> errors = await response.ShouldBeValidationProblemAsync();
        errors.Should().Contain(error =>
            error.Field == "skippedAt" && error.Code == ValidationErrorCodeDto.InvalidValue);
    }

    private async Task<HttpClient> CreateProfileAsync()
    {
        UserDto user = await _admin.CreateUserAsync(new { name = $"Radio {HttpClientExtensions.Unique()}" });
        CreatedSessionDto session = await _anonymous.CreateSessionAsync(user.Id);
        return _factory.CreateAuthorizedClient(session.Token);
    }

    private static async Task<RadioResultDto> SelectAsync(HttpClient client, object request)
    {
        HttpResponseMessage response = await client.PostAsJsonAsync(Path, request);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        return (await response.Content.ReadFromJsonAsync<RadioResultDto>(HttpClientExtensions.JsonOptions))!;
    }

    private object Request(
        string kind,
        Guid? seedId = null,
        string[]? played = null,
        string[]? skipped = null,
        string[]? excluded = null,
        int? count = null)
    {
        return new
        {
            station = new { kind, seedId },
            playedTrackIds = played?.Select(title => Track(title).Id).ToArray(),
            skippedTrackIds = skipped?.Select(title => Track(title).Id).ToArray(),
            excludedTrackIds = excluded?.Select(title => Track(title).Id).ToArray(),
            count,
            audioFormats = new[] { "Mp3" },
        };
    }

    private TrackDto Track(string title)
    {
        return _tracks.Single(track => track.Title == title);
    }
}
