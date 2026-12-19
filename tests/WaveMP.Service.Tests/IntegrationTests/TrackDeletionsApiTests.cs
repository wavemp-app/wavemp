using System.Net;
using System.Net.Http.Json;
using AwesomeAssertions;
using WaveMP.Service.Dtos;
using WaveMP.Service.Tests.IntegrationTests.Extensions;
using WaveMP.Testing.Files;
using WaveMP.Testing.Media;

namespace WaveMP.Service.Tests.IntegrationTests;

/// <summary>
/// Deletes songs and single files of them with synthetic media made by ffmpeg: the files go into the trash, a song
/// that keeps an audio or video file keeps its rating and playlist entries, and a whole song leaves the library with
/// them. Each test deletes in an album of its own; the file watcher is off.
/// </summary>
[TestFixture]
[Category("Integration")]
public class TrackDeletionsApiTests
{
    private TemporaryDirectory _media = null!;
    private WaveMpWebApplicationFactory _factory = null!;
    private HttpClient _anonymous = null!;
    private HttpClient _admin = null!;
    private HttpClient _listener = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        _media = new TemporaryDirectory();
        await AudioAsync("Band/Keep/Keep.flac", AudioFormat.Flac, "Keep");
        await AudioAsync("Band/Keep/Keep.mp3", AudioFormat.Mp3, "Keep");
        await TestMediaGenerator.CreateImageAsync(_media.Combine("Band/Keep/Keep.jpg"), 60, 60);
        await AudioAsync("Band/Whole/Whole.mp3", AudioFormat.Mp3, "Whole");
        await TestMediaGenerator.CreateImageAsync(_media.Combine("Band/Whole/Whole.jpg"), 60, 60);
        await AudioAsync("Band/Last/Last.mp3", AudioFormat.Mp3, "Last");
        await TestMediaGenerator.CreateImageAsync(_media.Combine("Band/Last/Last.jpg"), 60, 60);
        await AudioAsync("Band/Other/Other.mp3", AudioFormat.Mp3, "Other");

        _factory = new WaveMpWebApplicationFactory(
            "wavemp_tests_service_track_deletions",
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

    private static IEnumerable<TestCaseData> Endpoints()
    {
        string path = $"/api/v1/tracks/{Guid.NewGuid()}";
        string body = $$"""{"fileIds":["{{Guid.NewGuid()}}"]}""";
        yield return new TestCaseData("GET", $"{path}/deletion-preview", null)
            .SetArgDisplayNames("GetTrackDeletionPreview");
        yield return new TestCaseData("DELETE", path, null).SetArgDisplayNames("DeleteTrack");
        yield return new TestCaseData("POST", $"{path}/file-deletions/preview", body)
            .SetArgDisplayNames("PreviewTrackFileDeletion");
        yield return new TestCaseData("POST", $"{path}/file-deletions", body).SetArgDisplayNames("DeleteTrackFiles");
    }

    [TestCaseSource(nameof(Endpoints))]
    public async Task Endpoints_WithoutSession_ReturnUnauthorized(string method, string path, string? body)
    {
        await (await _anonymous.SendJsonAsync(method, path, body))
            .ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "auth.unauthorized");
    }

    [TestCaseSource(nameof(Endpoints))]
    public async Task Endpoints_AsUser_ReturnForbidden(string method, string path, string? body)
    {
        await (await _listener.SendJsonAsync(method, path, body))
            .ShouldBeProblemAsync(HttpStatusCode.Forbidden, "auth.forbidden");
    }

    [Test]
    public async Task CreateSession_Admin_MayDeleteSongs()
    {
        ProfileDto admin = await _anonymous.GetBuiltInAdminAsync();

        (await _anonymous.CreateSessionAsync(admin.Id)).Session.Permissions.Should().Contain(PermissionDto.DeleteSongs);
    }

    [Test]
    public async Task DeleteTrackFiles_OneOfTwoAudioFiles_GoesIntoTheTrashAndTheSongKeepsItsData()
    {
        TrackDto track = await TrackAsync("Keep");
        await RateAsync(track.Id, 4);
        Guid playlistId = await AddToPlaylistAsync(track.Id);
        IReadOnlyList<MediaFileDto> files = await FilesAsync(track.Id);
        MediaFileDto mp3 = files.Single(file => file.FileName == "Keep.mp3");
        string body = $$"""{"fileIds":["{{mp3.Id}}"]}""";

        TrackDeletionDto preview = await PostAsync($"/api/v1/tracks/{track.Id}/file-deletions/preview", body);

        preview.Should().BeEquivalentTo(new
        {
            TrackId = track.Id,
            DeletesSong = false,
            TotalSizeBytes = mp3.Size,
            RemainingFileCount = 2,
            PlayCount = 0,
            RatingCount = 0,
            PlaylistEntryCount = 0,
            FavoriteCount = 0,
        });
        preview.Files.Should().ContainSingle().Which.Should().BeEquivalentTo(new
        {
            mp3.Id,
            RelativePath = "Band/Keep/Keep.mp3",
            Kind = MediaFileKindDto.Audio,
            SizeBytes = mp3.Size,
        });
        File.Exists(_media.Combine("Band/Keep/Keep.mp3")).Should().BeTrue();

        TrackDeletionDto deleted = await PostAsync($"/api/v1/tracks/{track.Id}/file-deletions", body);

        deleted.Should().BeEquivalentTo(preview);
        File.Exists(_media.Combine("Band/Keep/Keep.mp3")).Should().BeFalse();
        File.Exists(_media.Combine("Band/Keep/Keep.flac")).Should().BeTrue();
        (await FilesAsync(track.Id)).Select(file => file.FileName).Should().BeEquivalentTo("Keep.flac", "Keep.jpg");
        TrackDto kept = await _admin.GetJsonAsync<TrackDto>($"/api/v1/tracks/{track.Id}");
        kept.Rating.Should().Be(4);
        (await PlaylistTrackIdsAsync(playlistId)).Should().Equal(track.Id);
        TrashedFileDto trashed = (await TrashedAsync()).Should()
            .ContainSingle(file => file.OriginalPath == "Band/Keep/Keep.mp3").Subject;
        (trashed.Reason, trashed.SizeBytes).Should().Be((TrashReasonDto.Deleted, mp3.Size));
    }

    [Test]
    public async Task DeleteTrack_WholeSong_LeavesTheLibraryWithItsDataAndItsAlbum()
    {
        TrackDto track = await TrackAsync("Whole");
        await RateAsync(track.Id, 5);
        Guid playlistId = await AddToPlaylistAsync(track.Id);

        TrackDeletionDto preview = await _admin.GetJsonAsync<TrackDeletionDto>(
            $"/api/v1/tracks/{track.Id}/deletion-preview");

        preview.Should().BeEquivalentTo(new
        {
            DeletesSong = true,
            RemainingFileCount = 0,
            RatingCount = 1,
            PlaylistEntryCount = 1,
        });
        preview.Files.Select(file => file.RelativePath).Should().Equal("Band/Whole/Whole.jpg", "Band/Whole/Whole.mp3");
        preview.TotalSizeBytes.Should().Be(preview.Files.Sum(file => file.SizeBytes));

        HttpResponseMessage response = await _admin.DeleteAsync($"/api/v1/tracks/{track.Id}");

        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        (await response.Content.ReadFromJsonAsync<TrackDeletionDto>(HttpClientExtensions.JsonOptions))
            .Should().BeEquivalentTo(preview);
        File.Exists(_media.Combine("Band/Whole/Whole.mp3")).Should().BeFalse();
        File.Exists(_media.Combine("Band/Whole/Whole.jpg")).Should().BeFalse();
        await (await _admin.GetAsync($"/api/v1/tracks/{track.Id}"))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "track.not_found");
        await (await _admin.GetAsync($"/api/v1/albums/{track.Album!.Id}"))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "album.not_found");
        (await PlaylistTrackIdsAsync(playlistId)).Should().BeEmpty();
        (await TrashedAsync()).Where(file => file.DirectoryPath == "Band/Whole")
            .Select(file => (file.FileName, file.Reason))
            .Should().BeEquivalentTo([("Whole.mp3", TrashReasonDto.Deleted), ("Whole.jpg", TrashReasonDto.Deleted)]);
        await (await _admin.DeleteAsync($"/api/v1/tracks/{track.Id}"))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "track.not_found");
    }

    [Test]
    public async Task DeleteTrackFiles_TheLastAudioFile_DeletesTheWholeSong()
    {
        TrackDto track = await TrackAsync("Last");
        MediaFileDto mp3 = (await FilesAsync(track.Id)).Single(file => file.FileName == "Last.mp3");
        string body = $$"""{"fileIds":["{{mp3.Id}}"]}""";

        TrackDeletionDto preview = await PostAsync($"/api/v1/tracks/{track.Id}/file-deletions/preview", body);

        preview.DeletesSong.Should().BeTrue();
        preview.Files.Select(file => file.RelativePath).Should().Equal("Band/Last/Last.jpg", "Band/Last/Last.mp3");

        (await PostAsync($"/api/v1/tracks/{track.Id}/file-deletions", body)).Should().BeEquivalentTo(preview);
        File.Exists(_media.Combine("Band/Last/Last.jpg")).Should().BeFalse();
        await (await _admin.GetAsync($"/api/v1/tracks/{track.Id}"))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "track.not_found");
    }

    [Test]
    public async Task DeleteTrackFiles_AFileOfAnotherSong_ReturnsNotFoundAndDeletesNothing()
    {
        TrackDto other = await TrackAsync("Other");
        TrackDto keep = await TrackAsync("Keep");
        Guid foreign = (await FilesAsync(keep.Id)).First().Id;
        string body = $$"""{"fileIds":["{{foreign}}"]}""";

        await (await _admin.SendJsonAsync("POST", $"/api/v1/tracks/{other.Id}/file-deletions/preview", body))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "track.file_not_found");
        await (await _admin.SendJsonAsync("POST", $"/api/v1/tracks/{other.Id}/file-deletions", body))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "track.file_not_found");

        File.Exists(_media.Combine("Band/Other/Other.mp3")).Should().BeTrue();
        (await FilesAsync(keep.Id)).Should().Contain(file => file.Id == foreign);
    }

    [Test]
    public async Task DeleteTrackFiles_WithoutFiles_ReturnsTheErrorOfTheField()
    {
        TrackDto other = await TrackAsync("Other");

        ValidationErrorDto error = (await (await _admin.SendJsonAsync(
                "POST",
                $"/api/v1/tracks/{other.Id}/file-deletions",
                """{"fileIds":[]}""")).ShouldBeValidationProblemAsync())
            .Should().ContainSingle().Subject;

        (error.Field, error.Code).Should().Be(("fileIds", ValidationErrorCodeDto.MinItems));
    }

    [Test]
    public async Task GetTrackDeletionPreview_UnknownSong_ReturnsNotFound()
    {
        await (await _admin.GetAsync($"/api/v1/tracks/{Guid.NewGuid()}/deletion-preview"))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "track.not_found");
    }

    private async Task AudioAsync(string path, AudioFormat format, string title)
    {
        await TestMediaGenerator.CreateAudioAsync(
            _media.Combine(path),
            format,
            new TestTags { Artist = "Band", AlbumArtist = "Band", Album = title, Title = title });
    }

    private async Task<TrackDto> TrackAsync(string title)
    {
        PageDto<TrackDto> tracks = await _admin.GetJsonAsync<PageDto<TrackDto>>("/api/v1/tracks?limit=100");
        return tracks.Items.Single(track => track.Title == title);
    }

    private async Task<IReadOnlyList<MediaFileDto>> FilesAsync(Guid trackId)
    {
        return (await _admin.GetJsonAsync<PageDto<MediaFileDto>>($"/api/v1/tracks/{trackId}/files?limit=100")).Items;
    }

    private async Task<TrackDeletionDto> PostAsync(string path, string body)
    {
        HttpResponseMessage response = await _admin.SendJsonAsync("POST", path, body);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<TrackDeletionDto>(HttpClientExtensions.JsonOptions))!;
    }

    private async Task RateAsync(Guid trackId, int rating)
    {
        HttpResponseMessage response = await _admin.SendJsonAsync(
            "PUT",
            $"/api/v1/tracks/{trackId}/rating",
            $$"""{"rating":{{rating}}}""");
        response.StatusCode.Should().Be(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
    }

    private async Task<Guid> AddToPlaylistAsync(Guid trackId)
    {
        HttpResponseMessage created = await _admin.SendJsonAsync(
            "POST",
            "/api/v1/me/playlists",
            $$"""{"name":"Mix {{HttpClientExtensions.Unique()}}"}""");
        created.StatusCode.Should().Be(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        PlaylistDto playlist =
            (await created.Content.ReadFromJsonAsync<PlaylistDto>(HttpClientExtensions.JsonOptions))!;
        HttpResponseMessage added = await _admin.SendJsonAsync(
            "POST",
            $"/api/v1/me/playlists/{playlist.Id}/tracks",
            $$"""{"trackIds":["{{trackId}}"]}""");
        added.StatusCode.Should().Be(HttpStatusCode.Created, await added.Content.ReadAsStringAsync());
        return playlist.Id;
    }

    private async Task<IReadOnlyList<Guid?>> PlaylistTrackIdsAsync(Guid playlistId)
    {
        PageDto<PlaylistEntryDto> entries = await _admin.GetJsonAsync<PageDto<PlaylistEntryDto>>(
            $"/api/v1/me/playlists/{playlistId}/tracks?limit=100");
        return [.. entries.Items.Select(entry => entry.Track?.Id)];
    }

    private async Task<IReadOnlyList<TrashedFileDto>> TrashedAsync()
    {
        return (await _admin.GetJsonAsync<PageDto<TrashedFileDto>>("/api/v1/trash/files?limit=100")).Items;
    }
}
