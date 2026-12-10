using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using AwesomeAssertions;
using WaveMP.Service.Dtos;
using WaveMP.Service.Tests.IntegrationTests.Extensions;
using WaveMP.Testing.Files;
using WaveMP.Testing.Media;

namespace WaveMP.Service.Tests.IntegrationTests;

/// <summary>
/// Imports of playlists through the API with a small library of synthetic media: songs of the library are found,
/// missing songs stay in the playlists as wanted songs without file, a file found later is attached and keeps the id
/// of the wanted song, and the admin decides on possible matches.
/// </summary>
[TestFixture]
[Category("Integration")]
public class PlaylistImportsApiTests
{
    private const string PreviewPath = "/api/v1/me/playlist-import-previews";
    private const string ImportPath = "/api/v1/me/playlist-imports";
    private const string WantedPath = "/api/v1/wanted-tracks";

    private TemporaryDirectory _media = null!;
    private WaveMpWebApplicationFactory _factory = null!;
    private HttpClient _anonymous = null!;
    private HttpClient _admin = null!;
    private HttpClient _listener = null!;
    private UserDto _listenerUser = null!;
    private IReadOnlyList<TrackDto> _tracks = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        _media = new TemporaryDirectory();
        await CreateTrackAsync("Alpha", "One", "First");
        await CreateTrackAsync("Alpha", "One", "Second");
        await CreateTrackAsync("Beta", "Two", "Third");
        _factory = new WaveMpWebApplicationFactory(
            "wavemp_tests_service_playlist_imports",
            freshDatabase: true,
            mediaPath: _media.Path);
        _anonymous = _factory.CreateClient();
        _admin = await _factory.CreateAdminClientAsync();
        _listenerUser = await _admin.CreateUserAsync(new { name = $"Listener {HttpClientExtensions.Unique()}" });
        _listener = _factory.CreateAuthorizedClient((await _anonymous.CreateSessionAsync(_listenerUser.Id)).Token);
        await ScanAsync();
        _tracks = (await _admin.GetJsonAsync<PageDto<TrackDto>>("/api/v1/tracks?limit=100")).Items;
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

    [Test]
    public async Task Imports_WithoutTokenOrAsProfile_AreRefusedWhereTheyBelongToTheAdmin()
    {
        (await _anonymous.PostAsync(PreviewPath, Content("x"))).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await _anonymous.PostAsJsonAsync(ImportPath, new { })).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await _listener.GetAsync(WantedPath)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await _listener.PatchAsJsonAsync($"{WantedPath}/{Guid.NewGuid()}", new { declined = true }))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task Preview_M3uFile_TellsForEverySongWhetherTheLibraryHasIt()
    {
        string file = """
            #EXTM3U
            #PLAYLIST:From Elsewhere
            #EXTINF:1,Alpha - First
            /other/computer/First.mp3
            #EXTINF:200,Nobody - Missing Song
            Missing Song.mp3
            #EXTINF:1,Beta - Third (Live)
            Third (Live).mp3
            """;

        HttpResponseMessage response = await _listener.PostAsync(PreviewPath + "?fileName=list.m3u", Content(file));

        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        PlaylistImportPreviewDto preview =
            (await response.Content.ReadFromJsonAsync<PlaylistImportPreviewDto>(HttpClientExtensions.JsonOptions))!;
        preview.Format.Should().Be(PlaylistFileFormatDto.M3u);
        PreviewedPlaylistDto playlist = preview.Playlists.Should().ContainSingle().Subject;
        playlist.Name.Should().Be("From Elsewhere");
        playlist.Songs.Select(song => (song.Title, song.Status, song.PossibleMatchCount)).Should().Equal(
            ("First", ImportSongStatusDto.InLibrary, 0),
            ("Missing Song", ImportSongStatusDto.Missing, 0),
            ("Third (Live)", ImportSongStatusDto.Missing, 1));
        playlist.Songs[0].TrackId.Should().Be(Track("First").Id);
        (playlist.SongCount, playlist.InLibraryCount, playlist.WantedCount, playlist.PossibleMatchCount)
            .Should().Be((3, 1, 2, 1));

        // Nothing is stored by a preview.
        (await _admin.GetJsonAsync<PageDto<WantedTrackDto>>(WantedPath + "?q=Missing Song")).Total.Should().Be(0);
    }

    [Test]
    public async Task Preview_UnreadableEmptyOrTooLargeFile_ReturnsItsProblem()
    {
        await (await _listener.PostAsync(PreviewPath, Content("no playlist\nat all")))
            .ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity, "playlist.import_unrecognized");
        await (await _listener.PostAsync(PreviewPath + "?fileName=empty.m3u", Content("#EXTM3U\n")))
            .ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity, "playlist.import_empty");
        ByteArrayContent large = new(new byte[(64 * 1024 * 1024) + 1]);
        large.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        await (await _listener.PostAsync(PreviewPath, large))
            .ShouldBeProblemAsync(HttpStatusCode.RequestEntityTooLarge, "playlist.import_too_large");
    }

    [Test]
    public async Task Import_InvalidRequests_ReturnValidationProblems()
    {
        await (await _listener.PostAsJsonAsync(ImportPath, new { playlists = Array.Empty<object>() }))
            .ShouldBeValidationProblemAsync();
        await (await _listener.PostAsJsonAsync(
                ImportPath,
                new { playlists = new[] { new { name = "No songs", songs = Array.Empty<object>() } } }))
            .ShouldBeValidationProblemAsync();
        await (await _listener.PostAsJsonAsync(
                ImportPath,
                new
                {
                    playlists = new[] { new { name = "x", songs = new[] { new { title = new string('t', 600) } } } },
                }))
            .ShouldBeValidationProblemAsync();
        await (await _listener.PostAsJsonAsync(
                ImportPath,
                new { playlists = new[] { new { name = "   ", songs = new[] { new { title = "Song" } } } } }))
            .ShouldBeValidationProblemAsync();
    }

    [Test]
    public async Task Import_MissingSong_StaysAtItsPlaceUntilItsFileIsFoundAndThenKeepsItsId()
    {
        string title = "Arrives " + HttpClientExtensions.Unique();
        PlaylistDto playlist = await ImportAsync(
            "Waiting",
            Song("First", "Alpha"),
            Song(title, "Gamma", "Later", 1000),
            Song("Second", "Alpha"));
        playlist.TrackCount.Should().Be(2);
        playlist.WantedCount.Should().Be(1);
        IReadOnlyList<PlaylistEntryDto> entries = await EntriesAsync(playlist.Id);
        entries.Select(entry => entry.Track?.Title ?? entry.WantedTrack!.Title).Should()
            .Equal("First", title, "Second");
        PlaylistEntryDto wantedEntry = entries[1];
        wantedEntry.Track.Should().BeNull();
        wantedEntry.WantedTrack!.Should().BeEquivalentTo(new
        {
            Title = title,
            Artist = "Gamma",
            Album = "Later",
            DurationMilliseconds = 1000L,
            Declined = false,
        });
        Guid wantedId = wantedEntry.WantedTrack.Id;

        // The wanted song is no track: not listed, not found, not playable.
        (await _admin.GetAsync($"/api/v1/tracks/{wantedId}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await _admin.GetJsonAsync<SearchResultDto>($"/api/v1/search?q={Uri.EscapeDataString(title)}"))
            .Tracks.Total.Should().Be(0);
        WantedTrackDto listed = (await _admin.GetJsonAsync<PageDto<WantedTrackDto>>(
            $"{WantedPath}?q={Uri.EscapeDataString(title)}")).Items.Single();
        listed.Wishes.Should().ContainSingle().Which.Should().BeEquivalentTo(new
        {
            UserId = _listenerUser.Id,
            UserName = _listenerUser.Name,
            PlaylistId = playlist.Id,
            PlaylistName = "Waiting",
        });

        await CreateTrackAsync("Gamma", "Later", title);
        await ScanAsync();

        IReadOnlyList<PlaylistEntryDto> after = await EntriesAsync(playlist.Id);
        after.Select(entry => entry.Id).Should().Equal(entries.Select(entry => entry.Id));
        after[1].WantedTrack.Should().BeNull();
        after[1].Track!.Id.Should().Be(wantedId);
        after[1].Track!.Title.Should().Be(title);
        (await _listener.GetJsonAsync<PlaylistDto>($"/api/v1/me/playlists/{playlist.Id}")).WantedCount
            .Should().Be(0);
        (await _admin.GetAsync($"{WantedPath}/{wantedId}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Decline_SongStaysInThePlaylistsMarkedAndLeavesTheListOfWantedSongs()
    {
        string title = "Never " + HttpClientExtensions.Unique();
        PlaylistDto playlist = await ImportAsync("Declined", Song(title, "Delta"));
        Guid wantedId = (await EntriesAsync(playlist.Id)).Single().WantedTrack!.Id;

        HttpResponseMessage response = await _admin.PatchAsJsonAsync(
            $"{WantedPath}/{wantedId}",
            new { declined = true });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<WantedTrackDto>(HttpClientExtensions.JsonOptions))!.DeclinedAt
            .Should().NotBeNull();
        (await EntriesAsync(playlist.Id)).Single().WantedTrack!.Declined.Should().BeTrue();
        string query = "q=" + Uri.EscapeDataString(title);
        (await _admin.GetJsonAsync<PageDto<WantedTrackDto>>($"{WantedPath}?{query}")).Total.Should().Be(0);
        (await _admin.GetJsonAsync<PageDto<WantedTrackDto>>($"{WantedPath}?state=Declined&{query}")).Total
            .Should().Be(1);

        await _admin.PatchAsJsonAsync($"{WantedPath}/{wantedId}", new { declined = false });
        (await _admin.GetJsonAsync<PageDto<WantedTrackDto>>($"{WantedPath}?{query}")).Total.Should().Be(1);
        await (await _admin.PatchAsJsonAsync($"{WantedPath}/{Guid.NewGuid()}", new { declined = true }))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "wanted.not_found");
    }

    [Test]
    public async Task PossibleMatch_ShownInTheReviewInboxAndConfirmed_TheEntryRefersToTheSongOfTheLibrary()
    {
        PlaylistDto playlist = await ImportAsync("Live", Song("Third (Live)", "Beta"), Song("Second (Demo)", "Alpha"));
        IReadOnlyList<PlaylistEntryDto> entries = await EntriesAsync(playlist.Id);
        Guid third = entries[0].WantedTrack!.Id;
        Guid second = entries[1].WantedTrack!.Id;
        WantedTrackDto wanted = await _admin.GetJsonAsync<WantedTrackDto>($"{WantedPath}/{third}");
        Guid thirdTrack = Track("Third").Id;
        wanted.PossibleMatches.Should().ContainSingle().Which.Track.Should().BeEquivalentTo(new
        {
            Id = thirdTrack,
            Title = "Third",
            Artists = new[] { "Beta" },
            Album = "Two",
            HasAudio = true,
        });
        wanted.PossibleMatches[0].Comparison.Should().BeEquivalentTo(new SongComparisonDto
        {
            Title = FieldAgreementDto.Different,
            Artist = FieldAgreementDto.Same,
            Album = FieldAgreementDto.Unknown,
            Duration = FieldAgreementDto.Unknown,
        });
        PageDto<TrackReviewDto> reviews = await _admin.GetJsonAsync<PageDto<TrackReviewDto>>(
            "/api/v1/track-reviews?limit=100");
        reviews.Items.Single(review => review.TrackId == thirdTrack).PossibleMatchCount.Should().BeGreaterThan(0);
        (await _admin.GetJsonAsync<PageDto<WantedTrackDto>>(
                $"{WantedPath}?state=PossibleMatches&trackId={Track("Third").Id}")).Items
            .Select(item => item.Id).Should().Contain(third);

        HttpResponseMessage confirmed = await _admin.PutAsJsonAsync(
            $"{WantedPath}/{third}/track",
            new { trackId = Track("Third").Id });
        HttpResponseMessage dismissed = await _admin.DeleteAsync(
            $"{WantedPath}/{second}/possible-matches/{Track("Second").Id}");

        confirmed.StatusCode.Should().Be(HttpStatusCode.NoContent);
        dismissed.StatusCode.Should().Be(HttpStatusCode.NoContent);
        IReadOnlyList<PlaylistEntryDto> after = await EntriesAsync(playlist.Id);
        after[0].Track!.Id.Should().Be(Track("Third").Id);
        after[1].WantedTrack!.Id.Should().Be(second);
        (await _admin.GetJsonAsync<WantedTrackDto>($"{WantedPath}/{second}")).PossibleMatches.Should().BeEmpty();
        await (await _admin.PutAsJsonAsync($"{WantedPath}/{third}/track", new { trackId = Track("Third").Id }))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "wanted.not_found");
        await (await _admin.PutAsJsonAsync($"{WantedPath}/{second}/track", new { trackId = Guid.NewGuid() }))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "track.not_found");
        await (await _admin.DeleteAsync($"{WantedPath}/{second}/possible-matches/{Guid.NewGuid()}"))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "wanted.match_not_found");
    }

    [Test]
    public async Task Import_SameMissingSongByTwoProfiles_IsOneWantedSongWithBothWishes()
    {
        string title = "Shared " + HttpClientExtensions.Unique();
        PlaylistDto mine = await ImportAsync("Mine", Song(title, "Epsilon"));
        HttpResponseMessage response = await _admin.PostAsJsonAsync(
            ImportPath,
            new { playlists = new[] { new { name = "Admin's", songs = new[] { Song(title, "Epsilon") } } } });
        response.StatusCode.Should().Be(HttpStatusCode.Created);

        WantedTrackDto wanted = (await _admin.GetJsonAsync<PageDto<WantedTrackDto>>(
            $"{WantedPath}?q={Uri.EscapeDataString(title)}")).Items.Single();
        wanted.Wishes.Select(wish => wish.PlaylistName).Should().BeEquivalentTo(["Mine", "Admin's"]);
        wanted.Profiles.Should().HaveCount(2);
        wanted.Profiles.SelectMany(profile => profile.Playlists).Select(item => item.Name)
            .Should().BeEquivalentTo(["Mine", "Admin's"]);
        (await EntriesAsync(mine.Id)).Single().WantedTrack!.Id.Should().Be(wanted.Id);
    }

    private async Task<PlaylistDto> ImportAsync(string name, params object[] songs)
    {
        HttpResponseMessage response = await _listener.PostAsJsonAsync(
            ImportPath,
            new { playlists = new[] { new { name, songs } } });
        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        PlaylistImportDto result =
            (await response.Content.ReadFromJsonAsync<PlaylistImportDto>(HttpClientExtensions.JsonOptions))!;
        PlaylistDto playlist = result.Playlists.Single().Playlist;
        response.Headers.Location!.AbsolutePath.Should().EndWith($"/api/v1/me/playlists/{playlist.Id}");
        return playlist;
    }

    private async Task<IReadOnlyList<PlaylistEntryDto>> EntriesAsync(Guid playlistId)
    {
        return (await _listener.GetJsonAsync<PageDto<PlaylistEntryDto>>(
            $"/api/v1/me/playlists/{playlistId}/tracks?limit=100")).Items;
    }

    private static object Song(string title, string artist, string? album = null, long? durationMilliseconds = null)
    {
        return new { title, artists = new[] { artist }, album, durationMilliseconds };
    }

    private TrackDto Track(string title)
    {
        return _tracks.Single(track => track.Title == title);
    }

    private static ByteArrayContent Content(string text)
    {
        ByteArrayContent content = new(Encoding.UTF8.GetBytes(text));
        content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        return content;
    }

    private async Task ScanAsync()
    {
        HttpResponseMessage response = await _admin.PostAsync("/api/v1/scans", null);
        ScanDto queued = (await response.Content.ReadFromJsonAsync<ScanDto>(HttpClientExtensions.JsonOptions))!;
        ScanDto scan = await _admin.WaitForScanAsync(queued.Id);
        scan.Status.Should().Be(JobRunStatusDto.Succeeded);
    }

    private async Task CreateTrackAsync(string artist, string album, string title)
    {
        await TestMediaGenerator.CreateAudioAsync(
            _media.Combine($"{artist}/{album}/{title}.mp3"),
            AudioFormat.Mp3,
            new TestTags { Title = title, Artist = artist, Album = album });
    }
}
