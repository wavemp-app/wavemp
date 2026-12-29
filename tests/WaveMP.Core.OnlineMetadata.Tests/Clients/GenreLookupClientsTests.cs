using System.Net;
using AwesomeAssertions;
using WaveMP.Core.OnlineMetadata.Clients;
using WaveMP.Core.OnlineMetadata.Tests.Fakes;
using WaveMP.Core.Settings.Groups;
using WaveMP.Data.Entities;

namespace WaveMP.Core.OnlineMetadata.Tests.Clients;

/// <summary>
/// The clients of the lookup of missing genres with simulated answers of MusicBrainz, AcoustID, Last.fm and Discogs
/// in the shape of their official APIs. No request leaves the process.
/// </summary>
[TestFixture]
public class GenreLookupClientsTests
{
    private const string ApiKey = "0123456789abcdef0123456789abcdef";

    private static readonly Guid _recording = Guid.Parse("b1a9c0e9-d987-4042-ae91-78d6a3267d69");
    private static readonly Guid _releaseGroup = Guid.Parse("1b022e01-4da6-387b-8658-8678046e4cef");
    private static readonly Guid _artist = Guid.Parse("5b11f4ce-a62d-471e-81fc-a69a8278c7da");

    private OnlineClients _clients = null!;

    [SetUp]
    public void SetUp()
    {
        _clients = new OnlineClients(new OnlineMetadataSettings { GenreLookupEnabled = true });
    }

    [TearDown]
    public void TearDown()
    {
        _clients.Dispose();
    }

    [Test]
    public async Task GetRecordingAsync_ReadsGenresReleaseGroupsAndArtistsTheMostVotedFirst()
    {
        _clients.Handler.Respond(HttpStatusCode.OK, $$"""
            {
              "id": "{{_recording}}", "title": "Smells Like Teen Spirit",
              "genres": [
                { "name": "rock", "count": 3 }, { "name": "grunge", "count": 9 }, { "name": " ", "count": 50 }
              ],
              "artist-credit": [ { "name": "Nirvana", "artist": { "id": "{{_artist}}", "name": "Nirvana" } } ],
              "releases": [
                { "id": "c3b3b3b3-0000-4000-8000-000000000001", "release-group": { "id": "{{_releaseGroup}}" } },
                { "id": "c3b3b3b3-0000-4000-8000-000000000002", "release-group": { "id": "{{_releaseGroup}}" } }
              ]
            }
            """);

        OnlineResponse<MusicBrainzRecordingGenres> response =
            await _clients.MusicBrainzGenres.GetRecordingAsync(_recording);

        response.IsFound.Should().BeTrue();
        response.Value!.Genres.Select(genre => genre.Name).Should().Equal("grunge", "rock");
        response.Value.ReleaseGroupIds.Should().Equal(_releaseGroup);
        response.Value.ArtistIds.Should().Equal(_artist);
        _clients.Handler.Requests.Single().Url.Should().Be(
            $"https://musicbrainz.org/ws/2/recording/{_recording}"
            + "?inc=genres+artist-credits+releases+release-groups&fmt=json");
    }

    [Test]
    public async Task GetReleaseGroupGenresAsync_UnknownReleaseGroup_HasNoGenres()
    {
        _clients.Handler.Respond(HttpStatusCode.NotFound, """{ "error": "Not Found" }""");

        OnlineResponse<IReadOnlyList<OnlineGenre>> response =
            await _clients.MusicBrainzGenres.GetReleaseGroupGenresAsync(_releaseGroup);

        response.IsFound.Should().BeTrue();
        response.Value.Should().BeEmpty();
        _clients.Handler.Requests.Single().Url.Should().Be(
            $"https://musicbrainz.org/ws/2/release-group/{_releaseGroup}?inc=genres&fmt=json");
    }

    [Test]
    public async Task GetArtistGenresAsync_ReadsTheGenresOfTheArtist()
    {
        _clients.Handler.Respond(HttpStatusCode.OK, """{ "genres": [ { "name": "grunge", "count": 12 } ] }""");

        OnlineResponse<IReadOnlyList<OnlineGenre>> response =
            await _clients.MusicBrainzGenres.GetArtistGenresAsync(_artist);

        response.Value!.Should().Equal(new OnlineGenre("grunge", 12));
        _clients.Handler.Requests.Single().Url.Should().Contain($"/ws/2/artist/{_artist}?inc=genres");
    }

    [Test]
    public async Task GetGenreNamesAsync_ReadsOneGenrePerLine()
    {
        _clients.Handler.Respond(HttpStatusCode.OK, "acid house\nalternative rock\n\ngrunge\ngrunge\n");

        OnlineResponse<IReadOnlyList<string>> response = await _clients.MusicBrainzGenres.GetGenreNamesAsync();

        response.Value!.Should().Equal("acid house", "alternative rock", "grunge");
        _clients.Handler.Requests.Single().Url.Should().Be("https://musicbrainz.org/ws/2/genre/all?fmt=txt");
    }

    [Test]
    public async Task GetGenreNamesAsync_AnswerIsJson_IsUnavailable()
    {
        _clients.Handler.Respond(HttpStatusCode.OK, """{ "error": "busy" }""");

        OnlineResponse<IReadOnlyList<string>> response = await _clients.MusicBrainzGenres.GetGenreNamesAsync();

        response.Status.Should().Be(OnlineStatus.Unavailable);
    }

    [Test]
    public async Task Requests_LookupSwitchedOff_AreNotSent()
    {
        _clients.Settings.Current = new OnlineMetadataSettings { Enabled = true, GenreLookupEnabled = false };

        OnlineResponse<MusicBrainzRecordingGenres> recording =
            await _clients.MusicBrainzGenres.GetRecordingAsync(_recording);
        OnlineResponse<IReadOnlyList<OnlineGenre>> tags =
            await _clients.LastFm.GetArtistTagsAsync("Nirvana", ApiKey);
        OnlineResponse<IReadOnlyList<AcoustIdMatch>> matches =
            await _clients.AcoustId.LookUpAsync("AQAA", TimeSpan.FromMinutes(3), ApiKey);
        OnlineResponse<IReadOnlyList<DiscogsRelease>> releases =
            await _clients.Discogs.SearchReleasesAsync("Nirvana", "Lithium", null, ApiKey);

        recording.Status.Should().Be(OnlineStatus.Disabled);
        tags.Status.Should().Be(OnlineStatus.Disabled);
        matches.Status.Should().Be(OnlineStatus.Disabled);
        releases.Status.Should().Be(OnlineStatus.Disabled);
        _clients.Handler.Requests.Should().BeEmpty();
    }

    [Test]
    public async Task LookUpAsync_AcoustId_PostsTheFingerprintAndReadsTheRecordings()
    {
        _clients.Handler.Respond(HttpStatusCode.OK, $$"""
            {
              "status": "ok",
              "results": [
                { "id": "9ff43b6a-4f16-427c-93c2-92307ca505e0", "score": 0.97,
                  "recordings": [ { "id": "{{_recording}}" } ] },
                { "id": "a0000000-4f16-427c-93c2-92307ca505e0", "score": 0.42 }
              ]
            }
            """);

        OnlineResponse<IReadOnlyList<AcoustIdMatch>> response =
            await _clients.AcoustId.LookUpAsync("AQAAfingerprint", TimeSpan.FromSeconds(301.6), ApiKey);

        response.Value!.Should().HaveCount(2);
        response.Value[0].Score.Should().Be(0.97);
        response.Value[0].RecordingIds.Should().Equal(_recording);
        response.Value[1].RecordingIds.Should().BeEmpty();
        StubHandler.RecordedRequest request = _clients.Handler.Requests.Single();
        request.Method.Should().Be("POST");
        request.Url.Should().Be("https://api.acoustid.org/v2/lookup");
        request.Form.Should().Contain(new Dictionary<string, string>
        {
            ["client"] = ApiKey,
            ["duration"] = "302",
            ["fingerprint"] = "AQAAfingerprint",
            ["meta"] = "recordingids",
            ["format"] = "json",
        });
        request.Url.Should().NotContain(ApiKey);
    }

    [Test]
    public async Task LookUpAsync_AcoustIdError_IsUnavailable()
    {
        _clients.Handler.Respond(
            HttpStatusCode.BadRequest,
            """{ "status": "error", "error": { "code": 3, "message": "invalid fingerprint" } }""");

        OnlineResponse<IReadOnlyList<AcoustIdMatch>> response =
            await _clients.AcoustId.LookUpAsync("broken", TimeSpan.FromMinutes(3), ApiKey);

        response.Status.Should().Be(OnlineStatus.Unavailable);
    }

    [Test]
    public async Task CheckApiKeyAsync_AcoustIdUnknownKey_IsRejected()
    {
        _clients.Handler.Respond(
            HttpStatusCode.BadRequest,
            """{ "status": "error", "error": { "code": 4, "message": "invalid API key" } }""");

        ServiceKeyTestResult result = await _clients.AcoustId.CheckApiKeyAsync(ApiKey);

        result.Should().Be(ServiceKeyTestResult.Rejected);
        _clients.Handler.Requests.Single().Form.Should().ContainKey("trackid");
    }

    [Test]
    public async Task CheckApiKeyAsync_AcoustIdKnownKey_IsWorkingAlsoWhileTheLookupIsOff()
    {
        _clients.Settings.Current = new OnlineMetadataSettings();
        _clients.Handler.Respond(HttpStatusCode.OK, """{ "status": "ok", "results": [] }""");

        ServiceKeyTestResult result = await _clients.AcoustId.CheckApiKeyAsync(ApiKey);

        result.Should().Be(ServiceKeyTestResult.Working);
    }

    [Test]
    public async Task GetTrackTagsAsync_LastFm_PostsTheTrackAndReadsTheTagsTheStrongestFirst()
    {
        _clients.Handler.Respond(HttpStatusCode.OK, """
            {
              "toptags": {
                "tag": [
                  { "name": "seen live", "count": 40 },
                  { "name": "Grunge", "count": "100" },
                  { "name": "", "count": 90 },
                  { "name": "rock", "count": 140 }
                ],
                "@attr": { "artist": "Nirvana", "track": "Lithium" }
              }
            }
            """);

        OnlineResponse<IReadOnlyList<OnlineGenre>> response =
            await _clients.LastFm.GetTrackTagsAsync("Nirvana", "Lithium", ApiKey);

        response.Value!.Should().Equal(
            new OnlineGenre("Grunge", 100),
            new OnlineGenre("rock", 100),
            new OnlineGenre("seen live", 40));
        StubHandler.RecordedRequest request = _clients.Handler.Requests.Single();
        request.Method.Should().Be("POST");
        request.Url.Should().Be("https://ws.audioscrobbler.com/2.0/");
        request.Form.Should().Contain(new Dictionary<string, string>
        {
            ["method"] = "track.getTopTags",
            ["artist"] = "Nirvana",
            ["track"] = "Lithium",
            ["autocorrect"] = "1",
            ["api_key"] = ApiKey,
            ["format"] = "json",
        });
    }

    [Test]
    public async Task GetArtistTagsAsync_LastFmSingleTag_IsReadAsList()
    {
        _clients.Handler.Respond(HttpStatusCode.OK, """{ "toptags": { "tag": { "name": "grunge", "count": 100 } } }""");

        OnlineResponse<IReadOnlyList<OnlineGenre>> response =
            await _clients.LastFm.GetArtistTagsAsync("Nirvana", ApiKey);

        response.Value!.Should().Equal(new OnlineGenre("grunge", 100));
        _clients.Handler.Requests.Single().Form["method"].Should().Be("artist.getTopTags");
    }

    [Test]
    public async Task GetTrackTagsAsync_LastFmUnknownTrack_HasNoTags()
    {
        _clients.Handler.Respond(
            HttpStatusCode.BadRequest,
            """{ "error": 6, "message": "Track not found", "links": [] }""");

        OnlineResponse<IReadOnlyList<OnlineGenre>> response =
            await _clients.LastFm.GetTrackTagsAsync("Nobody", "Nothing", ApiKey);

        response.IsFound.Should().BeTrue();
        response.Value.Should().BeEmpty();
    }

    [Test]
    public async Task SearchReleasesAsync_Discogs_SendsTheTokenAndReadsGenresAndStyles()
    {
        _clients.Handler.Respond(HttpStatusCode.OK, """
            {
              "pagination": { "page": 1, "pages": 1, "items": 2 },
              "results": [
                { "title": "Nirvana - Nevermind", "genre": [], "style": [] },
                { "title": "Nirvana - Nevermind", "genre": [ "Rock" ], "style": [ "Grunge", "Alternative Rock" ] }
              ]
            }
            """);

        OnlineResponse<IReadOnlyList<DiscogsRelease>> response =
            await _clients.Discogs.SearchReleasesAsync("Nirvana", "Lithium", "Nevermind", ApiKey);

        DiscogsRelease release = response.Value!.Single();
        release.Genres.Should().Equal("Rock");
        release.Styles.Should().Equal("Grunge", "Alternative Rock");
        StubHandler.RecordedRequest request = _clients.Handler.Requests.Single();
        request.Url.Should().Be(
            "https://api.discogs.com/database/search?type=release&artist=Nirvana&track=Lithium&per_page=5"
            + "&release_title=Nevermind");
        request.Headers["Authorization"].Should().Be("Discogs token=" + ApiKey);
    }

    [Test]
    public async Task CheckTokenAsync_DiscogsUnknownToken_IsRejected()
    {
        _clients.Handler.Respond(HttpStatusCode.Unauthorized, """{ "message": "You must authenticate." }""");

        ServiceKeyTestResult result = await _clients.Discogs.CheckTokenAsync(ApiKey);

        result.Should().Be(ServiceKeyTestResult.Rejected);
        _clients.Handler.Requests.Single().Url.Should().Be("https://api.discogs.com/oauth/identity");
    }

    [Test]
    public async Task Requests_OfOneService_KeepItsRateLimit()
    {
        _clients.Handler.Respond(HttpStatusCode.OK, """{ "results": [] }""");

        await _clients.Discogs.SearchReleasesAsync("Nirvana", "Lithium", null, ApiKey);
        await _clients.Discogs.SearchReleasesAsync("Nirvana", "Polly", null, ApiKey);
        await _clients.LastFm.GetArtistTagsAsync("Nirvana", ApiKey);

        List<StubHandler.RecordedRequest> requests = _clients.Handler.Requests;
        (requests[1].SentAt - requests[0].SentAt).Should().BeGreaterThanOrEqualTo(
            OnlineLanes.Interval(OnlineLane.Discogs));

        // Another service does not wait for Discogs.
        (requests[2].SentAt - requests[1].SentAt).Should().BeLessThan(OnlineLanes.Interval(OnlineLane.Discogs));
    }
}
