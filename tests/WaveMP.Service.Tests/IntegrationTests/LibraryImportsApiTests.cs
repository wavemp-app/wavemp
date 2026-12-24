using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using AwesomeAssertions;
using WaveMP.Service.Dtos;
using WaveMP.Service.Tests.IntegrationTests.Extensions;
using WaveMP.Testing.Files;
using WaveMP.Testing.Libraries;
using WaveMP.Testing.Media;

namespace WaveMP.Service.Tests.IntegrationTests;

/// <summary>
/// Imports of the library file of the Apple music app or of iTunes through the API with a small library of synthetic
/// media: songs are found by their file or by title and artist, playlists, ratings and plays are taken over once,
/// and only an admin moves the dates added.
/// </summary>
[TestFixture]
[Category("Integration")]
public class LibraryImportsApiTests
{
    private const string PreviewPath = "/api/v1/me/library-import-previews";
    private const string ImportPath = "/api/v1/me/library-imports";

    private static readonly DateTimeOffset _added = new(2012, 4, 5, 6, 7, 8, TimeSpan.Zero);
    private static readonly DateTimeOffset _played = new(2026, 10, 11, 19, 45, 0, TimeSpan.Zero);

    private TemporaryDirectory _media = null!;
    private WaveMpWebApplicationFactory _factory = null!;
    private HttpClient _anonymous = null!;
    private HttpClient _admin = null!;
    private IReadOnlyList<TrackDto> _tracks = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        _media = new TemporaryDirectory();
        await CreateTrackAsync("Alpha", "One", "First");
        await CreateTrackAsync("Alpha", "One", "Second");
        await CreateTrackAsync("Beta", "Two", "Third");
        await CreateTrackAsync("Gamma", "Three", "Fourth");
        _factory = new WaveMpWebApplicationFactory(
            "wavemp_tests_service_library_imports",
            freshDatabase: true,
            mediaPath: _media.Path);
        _anonymous = _factory.CreateClient();
        _admin = await _factory.CreateAdminClientAsync();
        await ScanAsync();
        _tracks = (await _admin.GetJsonAsync<PageDto<TrackDto>>("/api/v1/tracks?limit=100")).Items;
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
    public async Task Imports_WithoutToken_AreRefused()
    {
        byte[] file = LibraryFile().ToBytes();
        (await _anonymous.PostAsync(PreviewPath, Content(file))).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await _anonymous.PostAsync(ImportPath, Content(file))).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task Preview_UnreadableEmptyOrTooLargeFile_ReturnsItsProblem()
    {
        using HttpClient listener = await CreateListenerAsync();

        await (await listener.PostAsync(PreviewPath, Content("#EXTM3U\na.mp3\n"u8.ToArray())))
            .ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity, "libraryimport.unrecognized");
        await (await listener.PostAsync(PreviewPath, Content(new AppleMusicLibraryFile().ToBytes())))
            .ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity, "libraryimport.empty");
        ByteArrayContent large = new(new byte[(64 * 1024 * 1024) + 1]);
        large.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        await (await listener.PostAsync(ImportPath, large))
            .ShouldBeProblemAsync(HttpStatusCode.RequestEntityTooLarge, "libraryimport.too_large");
    }

    [Test]
    public async Task Import_LibraryFile_TakesOverPlaylistsRatingsAndPlaysOnceAndNoDatesAddedForAProfile()
    {
        using HttpClient listener = await CreateListenerAsync();
        byte[] file = LibraryFile().ToBytes();

        LibraryImportDto preview = await PostAsync(listener, PreviewPath, file);

        (preview.SongCount, preview.MatchedCount, preview.UnmatchedCount).Should().Be((4, 3, 1));
        preview.UnmatchedSongs.Select(song => song.Title).Should().Equal("Missing Song");
        (preview.RatingCount, preview.NewRatingCount, preview.PlayedSongCount, preview.PlayCount)
            .Should().Be((1, 1, 2, 5));
        (preview.EarlierDateAddedCount, preview.MayChangeDatesAdded).Should().Be((1, false));
        preview.Playlists.Select(playlist => (playlist.Name, playlist.Status, playlist.WantedCount))
            .Should().Equal(("Road Trip", LibraryImportPlaylistStatusDto.New, 1));
        (await HistoryAsync(listener)).Should().BeEmpty();

        LibraryImportDto imported = await PostAsync(listener, ImportPath, file);

        (imported.NewRatingCount, imported.PlayCount, imported.EarlierDateAddedCount).Should().Be((1, 5, 0));
        LibraryImportPlaylistDto playlist = imported.Playlists.Single();
        playlist.Status.Should().Be(LibraryImportPlaylistStatusDto.Imported);
        IReadOnlyList<PlaylistEntryDto> entries = (await listener.GetJsonAsync<PageDto<PlaylistEntryDto>>(
            $"/api/v1/me/playlists/{playlist.PlaylistId}/tracks?limit=100")).Items;
        entries.Select(entry => entry.Track?.Id).Should().Equal(Track("Second").Id, Track("First").Id, null);
        entries[2].WantedTrack!.Title.Should().Be("Missing Song");
        (await listener.GetJsonAsync<TrackDto>($"/api/v1/tracks/{Track("First").Id}")).Rating.Should().Be(4);
        IReadOnlyList<PlayHistoryEntryDto> history = await HistoryAsync(listener);
        history.Should().HaveCount(5).And.OnlyContain(entry => entry.Imported && entry.PlayedAt == _played);
        history.Count(entry => entry.Track.Id == Track("First").Id).Should().Be(3);
        (await _admin.GetJsonAsync<TrackDto>($"/api/v1/tracks/{Track("Third").Id}")).FirstSeenAt
            .Should().Be(Track("Third").FirstSeenAt);

        // The same file again: the plays are replaced and the playlist exists.
        LibraryImportDto again = await PostAsync(listener, ImportPath, file);

        (again.NewRatingCount, again.PlayCount).Should().Be((0, 5));
        again.Playlists.Single().Status.Should().Be(LibraryImportPlaylistStatusDto.Exists);
        (await HistoryAsync(listener)).Should().HaveCount(5);
        (await listener.GetJsonAsync<PageDto<PlaylistDto>>("/api/v1/me/playlists?limit=100")).Total.Should().Be(1);
    }

    [Test]
    public async Task Import_ChosenParts_TakesOverOnlyThose()
    {
        using HttpClient listener = await CreateListenerAsync();

        LibraryImportDto imported = await PostAsync(
            listener,
            ImportPath + "?playlists=false&plays=false",
            LibraryFile().ToBytes());

        imported.NewRatingCount.Should().Be(1);
        imported.PlayCount.Should().Be(0);
        imported.Playlists.Single().Status.Should().Be(LibraryImportPlaylistStatusDto.Skipped);
        (await HistoryAsync(listener)).Should().BeEmpty();
        (await listener.GetJsonAsync<PageDto<PlaylistDto>>("/api/v1/me/playlists?limit=100")).Total.Should().Be(0);
    }

    [Test]
    public async Task Import_AsAdmin_MovesTheDatesAddedToEarlierDates()
    {
        // Its own songs, so the dates added of the other tests stay. A date in the future counts as now.
        byte[] file = new AppleMusicLibraryFile()
            .AddTrack(21, "Fourth", "Gamma", added: _added)
            .AddTrack(22, "Second", "Alpha", added: DateTimeOffset.UtcNow.AddDays(1))
            .ToBytes();

        LibraryImportDto imported = await PostAsync(
            _admin,
            ImportPath + "?playlists=false&ratings=false&plays=false",
            file);

        imported.MayChangeDatesAdded.Should().BeTrue();
        imported.EarlierDateAddedCount.Should().Be(1);
        (await _admin.GetJsonAsync<TrackDto>($"/api/v1/tracks/{Track("Fourth").Id}")).FirstSeenAt
            .Should().Be(_added);
        (await _admin.GetJsonAsync<TrackDto>($"/api/v1/tracks/{Track("Second").Id}")).FirstSeenAt
            .Should().Be(Track("Second").FirstSeenAt);
    }

    /// <summary>
    /// "First" by its tags, "Second" by the path of its file under other tags, "Third" with an early date added and a
    /// song the library does not have; a podcast does not count.
    /// </summary>
    private static AppleMusicLibraryFile LibraryFile()
    {
        return new AppleMusicLibraryFile()
            .AddTrack(11, "First", "Alpha", "Another Album", rating: 80, playCount: 3, lastPlayed: _played)
            .AddTrack(
                12,
                "Unknown Title",
                "Unknown Artist",
                location: "file://localhost/Users/someone/Music/Alpha/One/Second.mp3",
                playCount: 2,
                lastPlayed: _played)
            .AddTrack(13, "Third", "Beta", "Two", added: _added)
            .AddTrack(14, "Missing Song", "Nobody", "Nowhere", 200_000)
            .AddTrack(15, "Episode", "Host", kindKey: "Podcast")
            .AddPlaylist("Road Trip", 12, 11, 14);
    }

    private static async Task<LibraryImportDto> PostAsync(HttpClient client, string path, byte[] file)
    {
        HttpResponseMessage response = await client.PostAsync(path, Content(file));
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<LibraryImportDto>(HttpClientExtensions.JsonOptions))!;
    }

    private static async Task<IReadOnlyList<PlayHistoryEntryDto>> HistoryAsync(HttpClient client)
    {
        return (await client.GetJsonAsync<PageDto<PlayHistoryEntryDto>>("/api/v1/me/history?limit=100")).Items;
    }

    private async Task<HttpClient> CreateListenerAsync()
    {
        UserDto user = await _admin.CreateUserAsync(new { name = $"Listener {HttpClientExtensions.Unique()}" });
        return _factory.CreateAuthorizedClient((await _anonymous.CreateSessionAsync(user.Id)).Token);
    }

    private TrackDto Track(string title)
    {
        return _tracks.Single(track => track.Title == title);
    }

    private static ByteArrayContent Content(byte[] bytes)
    {
        ByteArrayContent content = new(bytes);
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
