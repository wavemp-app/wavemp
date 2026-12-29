using System.Net;
using System.Net.Http.Json;
using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WaveMP.Data;
using WaveMP.Data.Entities;
using WaveMP.Service.Dtos;
using WaveMP.Service.Tests.IntegrationTests.Extensions;
using WaveMP.Service.Tests.IntegrationTests.Waits;
using WaveMP.Testing.Files;
using WaveMP.Testing.Media;

namespace WaveMP.Service.Tests.IntegrationTests;

/// <summary>
/// The lookup of missing genres through the API, on a library of synthetic media: the settings, the job against a
/// simulated MusicBrainz (no request leaves the process), the proposals in the review inbox and applying and
/// dismissing them.
/// </summary>
[TestFixture]
[Category("Integration")]
public class GenreProposalsApiTests
{
    private const string ApplyUrl = "/api/v1/genre-proposals/applications";
    private const string ProposalsUrl = "/api/v1/track-reviews?genreProposals=true&limit=100";

    private static readonly Guid _lithium = Guid.Parse("b1a9c0e9-d987-4042-ae91-78d6a3267d69");
    private static readonly Guid _polly = Guid.Parse("c2a9c0e9-d987-4042-ae91-78d6a3267d69");

    private TemporaryDirectory _media = null!;
    private WaveMpWebApplicationFactory _factory = null!;
    private HttpClient _anonymous = null!;
    private HttpClient _admin = null!;
    private HttpClient _user = null!;
    private IReadOnlyList<TrackDto> _tracks = null!;
    private IReadOnlyList<TrackReviewDto> _proposed = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        _media = new TemporaryDirectory();
        await AudioAsync("Genres/Lithium.mp3", new TestTags { Title = "Lithium", Artist = "Nirvana" });
        await AudioAsync("Genres/Polly.mp3", new TestTags { Title = "Polly", Artist = "Nirvana" });
        await AudioAsync("Genres/Unknown.mp3", new TestTags { Title = "Unknown Song", Artist = "Nobody" });
        await AudioAsync("Genres/Dismissed.mp3", new TestTags { Title = "Dismissed", Artist = "Nobody" });
        await AudioAsync("Genres/Known.mp3", new TestTags { Title = "Known", Artist = "Nirvana", Genre = "Rock" });

        _factory = new WaveMpWebApplicationFactory(
            "wavemp_tests_service_genre_proposals",
            freshDatabase: true,
            mediaPath: _media.Path);
        _anonymous = _factory.CreateClient();
        _admin = await _factory.CreateAdminClientAsync();
        UserDto user = await _admin.CreateUserAsync(new { name = $"Listener {HttpClientExtensions.Unique()}" });
        CreatedSessionDto session = await _anonymous.CreateSessionAsync(user.Id);
        _user = _factory.CreateAuthorizedClient(session.Token);

        HttpResponseMessage settings = await _admin.SendJsonAsync(
            "PATCH",
            "/api/v1/settings/library",
            """{ "fileWatcherEnabled": false }""");
        settings.StatusCode.Should().Be(HttpStatusCode.OK, await settings.Content.ReadAsStringAsync());

        HttpResponseMessage response = await _admin.PostAsync("/api/v1/scans", null);
        ScanDto queued = (await response.Content.ReadFromJsonAsync<ScanDto>(HttpClientExtensions.JsonOptions))!;
        ScanDto scan = await _admin.WaitForScanAsync(queued.Id);
        scan.Status.Should().Be(JobRunStatusDto.Succeeded);
        _tracks = (await _admin.GetJsonAsync<PageDto<TrackDto>>("/api/v1/tracks?limit=100")).Items;

        // MusicBrainz knows Lithium and Polly with a genre each; everything else finds nothing.
        _factory.ArtistLookups
            .OnJson("https://musicbrainz.org/ws/2/recording?", $$"""
                {
                  "count": 2,
                  "recordings": [
                    { "id": "{{_lithium}}", "score": 100, "title": "Lithium",
                      "artist-credit": [ { "name": "Nirvana" } ] },
                    { "id": "{{_polly}}", "score": 100, "title": "Polly",
                      "artist-credit": [ { "name": "Nirvana" } ] }
                  ]
                }
                """)
            .OnJson(
                $"https://musicbrainz.org/ws/2/recording/{_lithium}",
                $$"""{ "id": "{{_lithium}}", "genres": [ { "name": "grunge", "count": 5 } ] }""")
            .OnJson(
                $"https://musicbrainz.org/ws/2/recording/{_polly}",
                $$"""{ "id": "{{_polly}}", "genres": [ { "name": "alternative rock", "count": 2 } ] }""");

        // Switching the lookup on starts a run at once.
        HttpResponseMessage enabled = await _admin.SendJsonAsync(
            "PATCH",
            "/api/v1/settings/online-metadata",
            """{ "genreLookupEnabled": true }""");
        enabled.StatusCode.Should().Be(HttpStatusCode.OK, await enabled.Content.ReadAsStringAsync());
        await BackgroundWait.UntilAsync(
            () => _admin.GetJsonAsync<JobDto>("/api/v1/jobs/genre-lookup"),
            job => job.LastRun is not null && job.State == JobStateDto.Idle,
            job => $"the lookup of genres is {job.State}");
        _proposed = await ProposalsAsync();
    }

    [OneTimeTearDown]
    public async Task OneTimeTearDown()
    {
        _user?.Dispose();
        _admin?.Dispose();
        _anonymous?.Dispose();
        await _factory.DeleteDatabaseAsync();
        await _factory.DisposeAsync();
        _media.Dispose();
    }

    [Test]
    public async Task GetJob_AfterTheLookup_SucceededAndAskedOnlyTheSimulatedServices()
    {
        JobDto job = await _admin.GetJsonAsync<JobDto>("/api/v1/jobs/genre-lookup");

        job.LastRun!.Status.Should().Be(JobRunStatusDto.Succeeded);
        _factory.ArtistLookups.Requests.Should().Contain(request =>
            request.Url.AbsoluteUri.StartsWith($"https://musicbrainz.org/ws/2/recording/{_lithium}"));
        _factory.ArtistLookups.Requests.Should().OnlyContain(request => request.Url.Host == "musicbrainz.org");
    }

    [Test]
    public async Task GetOnlineMetadataSettings_ShowsTheSwitchesOfTheLookup()
    {
        OnlineMetadataSettingsDto settings =
            await _admin.GetJsonAsync<OnlineMetadataSettingsDto>("/api/v1/settings/online-metadata");

        settings.GenreLookupEnabled.Should().BeTrue();
        settings.ApplyGenresAutomatically.Should().BeFalse();
    }

    [Test]
    public async Task ListTrackReviews_GenreProposals_ListsOnlyTheTracksWithAProposalAndItsSource()
    {
        TrackReviewDto lithium = _proposed.Single(item => item.Title == "Lithium");

        lithium.GenreProposal.Should().BeEquivalentTo(new
        {
            Genre = "Grunge",
            Source = GenreProposalSourceDto.MusicBrainzRecording,
            Identification = GenreLookupIdentificationDto.Search,
        });
        _proposed.Select(item => item.Title).Should().BeEquivalentTo(["Lithium", "Polly"]);
        lithium.MissingTags.Should().Contain(MetadataTagDto.Genre);
    }

    [Test]
    public async Task ApplyGenreProposals_OneAndMany_WritesTheGenresIntoTheFiles()
    {
        Guid polly = IdOf("Polly");
        Guid lithium = IdOf("Lithium");
        Guid unknown = IdOf("Unknown Song");

        GenreProposalApplicationDto one = await ApplyAsync(polly);
        GenreProposalApplicationDto many = await ApplyAsync(lithium, polly, unknown);

        one.AppliedCount.Should().Be(1);
        one.Tracks.Single().Should().BeEquivalentTo(new
        {
            TrackId = polly,
            Outcome = GenreProposalApplyOutcomeDto.Applied,
            Genre = "Alternative rock",
        });
        many.Tracks.Select(track => track.Outcome).Should().Equal(
            GenreProposalApplyOutcomeDto.Applied,
            GenreProposalApplyOutcomeDto.NoProposal,
            GenreProposalApplyOutcomeDto.NoProposal);
        many.AppliedCount.Should().Be(1);
        many.SkippedCount.Should().Be(2);
        // The written tracks as the review inbox shows them now: the genre is no longer missing, the proposal closed.
        TrackReviewDto written = one.Reviews.Should().ContainSingle().Which;
        written.TrackId.Should().Be(polly);
        written.MissingTags.Should().NotContain(MetadataTagDto.Genre);
        written.GenreProposal.Should().BeNull();
        many.Reviews.Select(item => item.TrackId).Should().Equal(lithium);
        many.Reviews.Single().MissingTags.Should().NotContain(MetadataTagDto.Genre);
        (await _admin.GetJsonAsync<TrackDto>($"/api/v1/tracks/{polly}")).Genre.Should().Be("Alternative rock");
        (await _admin.GetJsonAsync<TrackDto>($"/api/v1/tracks/{lithium}")).Genre.Should().Be("Grunge");
        (await ProposalsAsync()).Select(item => item.TrackId).Should().NotContain([polly, lithium]);
    }

    [Test]
    public async Task DismissGenreProposal_OpenProposal_RemovesItAndThenIsNotFound()
    {
        Guid track = IdOf("Dismissed");
        await ProposeAsync(track, "Shoegaze");
        (await ProposalsAsync()).Select(item => item.TrackId).Should().Contain(track);

        HttpResponseMessage dismissed = await _admin.DeleteAsync($"/api/v1/tracks/{track}/genre-proposal");
        HttpResponseMessage again = await _admin.DeleteAsync($"/api/v1/tracks/{track}/genre-proposal");

        dismissed.StatusCode.Should().Be(HttpStatusCode.NoContent);
        await again.ShouldBeProblemAsync(HttpStatusCode.NotFound, "genreproposal.not_found");
        (await ProposalsAsync()).Select(item => item.TrackId).Should().NotContain(track);
    }

    [Test]
    public async Task ApplyGenreProposals_WithoutTracks_ReturnsBadRequest()
    {
        HttpResponseMessage response = await _admin.SendJsonAsync("POST", ApplyUrl, """{ "trackIds": [] }""");

        await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "request.invalid");
    }

    [Test]
    public async Task GenreProposals_AsUser_ReturnsForbidden()
    {
        Guid track = IdOf("Unknown Song");

        HttpResponseMessage apply = await _user.SendJsonAsync("POST", ApplyUrl, $$"""{ "trackIds": ["{{track}}"] }""");
        HttpResponseMessage dismiss = await _user.DeleteAsync($"/api/v1/tracks/{track}/genre-proposal");
        HttpResponseMessage list = await _user.GetAsync(ProposalsUrl);

        await apply.ShouldBeProblemAsync(HttpStatusCode.Forbidden, "auth.forbidden");
        await dismiss.ShouldBeProblemAsync(HttpStatusCode.Forbidden, "auth.forbidden");
        await list.ShouldBeProblemAsync(HttpStatusCode.Forbidden, "auth.forbidden");
    }

    [Test]
    public async Task GenreProposals_WithoutToken_ReturnsUnauthorized()
    {
        HttpResponseMessage apply = await _anonymous.SendJsonAsync(
            "POST",
            ApplyUrl,
            $$"""{ "trackIds": ["{{Guid.NewGuid()}}"] }""");
        HttpResponseMessage dismiss = await _anonymous.DeleteAsync($"/api/v1/tracks/{Guid.NewGuid()}/genre-proposal");

        await apply.ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "auth.unauthorized");
        await dismiss.ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "auth.unauthorized");
    }

    private Guid IdOf(string title)
    {
        return _tracks.Single(track => track.Title == title).Id;
    }

    private async Task<IReadOnlyList<TrackReviewDto>> ProposalsAsync()
    {
        return (await _admin.GetJsonAsync<PageDto<TrackReviewDto>>(ProposalsUrl)).Items;
    }

    private async Task<GenreProposalApplicationDto> ApplyAsync(params Guid[] trackIds)
    {
        HttpResponseMessage response = await _admin.PostAsJsonAsync(
            ApplyUrl,
            new { trackIds },
            HttpClientExtensions.JsonOptions);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<GenreProposalApplicationDto>(
            HttpClientExtensions.JsonOptions))!;
    }

    /// <summary>
    /// A proposal as the lookup saves it, for a track the simulated services know nothing about.
    /// </summary>
    private async Task ProposeAsync(Guid trackId, string genre)
    {
        using IServiceScope scope = _factory.Services.CreateScope();
        WaveMpDbContext db = scope.ServiceProvider.GetRequiredService<WaveMpDbContext>();
        await db.GenreLookups.Where(lookup => lookup.TrackId == trackId).ExecuteDeleteAsync();
        db.GenreLookups.Add(new GenreLookup
        {
            TrackId = trackId,
            Status = GenreLookupStatus.Proposed,
            Genre = genre,
            Source = GenreProposalSource.Discogs,
            LookedUpAt = DateTimeOffset.UtcNow,
        });
        await db.SaveChangesAsync();
    }

    private Task AudioAsync(string relativePath, TestTags tags)
    {
        return TestMediaGenerator.CreateAudioAsync(_media.Combine(relativePath), AudioFormat.Mp3, tags);
    }
}
