using System.Globalization;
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
/// The trash of the media folder with synthetic media made by ffmpeg: a replaced cover goes into the trash, and the
/// admin restores it, deletes it for good or empties the trash. Each test replaces the cover of an album of its own;
/// the file watcher is off.
/// </summary>
[TestFixture]
[Category("Integration")]
public class TrashApiTests
{
    private const string FilesPath = "/api/v1/trash/files";
    private const string TrashFolder = ".wavemp-trash";
    private static readonly string[] _albums = ["Restore", "Taken", "Delete", "Empty", "Settings"];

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
        foreach (string album in _albums)
        {
            await TestMediaGenerator.CreateAudioAsync(
                _media.Combine($"Band/{album}/01 {album}.mp3"),
                AudioFormat.Mp3,
                new TestTags { Artist = "Band", AlbumArtist = "Band", Album = album, Title = album });
            await TestMediaGenerator.CreateImageAsync(_media.Combine($"Band/{album}/cover.png"), 60, 60);
        }

        // A song in the trash is no song of the library.
        await TestMediaGenerator.CreateAudioAsync(
            _media.Combine($"{TrashFolder}/{RecentMove()}/Band/Hidden/01 Hidden.mp3"),
            AudioFormat.Mp3,
            new TestTags { Artist = "Band", AlbumArtist = "Band", Album = "Hidden", Title = "Hidden" });
        using (TemporaryDirectory upload = new())
        {
            await TestMediaGenerator.CreateImageAsync(upload.Combine("upload.png"), 300, 300);
            _png = await File.ReadAllBytesAsync(upload.Combine("upload.png"));
        }

        _factory = new WaveMpWebApplicationFactory(
            "wavemp_tests_service_trash",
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
        string id = Guid.NewGuid().ToString();
        yield return new TestCaseData("GET", FilesPath).SetArgDisplayNames("ListTrashedFiles");
        yield return new TestCaseData("GET", "/api/v1/trash/summary").SetArgDisplayNames("GetTrashSummary");
        yield return new TestCaseData("POST", $"{FilesPath}/{id}/restorations").SetArgDisplayNames("Restore");
        yield return new TestCaseData("DELETE", $"{FilesPath}/{id}").SetArgDisplayNames("DeleteTrashedFile");
        yield return new TestCaseData("DELETE", FilesPath).SetArgDisplayNames("EmptyTrash");
        yield return new TestCaseData("GET", "/api/v1/settings/trash").SetArgDisplayNames("GetTrashSettings");
        yield return new TestCaseData("PATCH", "/api/v1/settings/trash").SetArgDisplayNames("UpdateTrashSettings");
    }

    [TestCaseSource(nameof(Endpoints))]
    public async Task Endpoints_WithoutSession_ReturnUnauthorized(string method, string path)
    {
        await (await _anonymous.SendJsonAsync(method, path, method == "PATCH" ? "{}" : null))
            .ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "auth.unauthorized");
    }

    [TestCaseSource(nameof(Endpoints))]
    public async Task Endpoints_AsUser_ReturnForbidden(string method, string path)
    {
        await (await _listener.SendJsonAsync(method, path, method == "PATCH" ? "{}" : null))
            .ShouldBeProblemAsync(HttpStatusCode.Forbidden, "auth.forbidden");
    }

    [Test]
    public async Task Scan_SongInTheTrash_IsNoSongOfTheLibrary()
    {
        PageDto<TrackDto> tracks = await _admin.GetJsonAsync<PageDto<TrackDto>>("/api/v1/tracks?limit=100");

        tracks.Items.Select(track => track.Title).Should().BeEquivalentTo(_albums);
    }

    [Test]
    public async Task RestoreTrashedFile_ReplacedCover_IsListedAndPutBackAtItsPath()
    {
        byte[] original = await File.ReadAllBytesAsync(_media.Combine("Band/Restore/cover.png"));
        TrashedFileDto file = await ReplaceCoverAsync("Restore");

        file.SourceName.Should().NotBeNullOrWhiteSpace();
        (file.FileName, file.DirectoryPath).Should().Be(("cover.png", "Band/Restore"));
        file.SizeBytes.Should().Be(original.LongLength);
        file.Reason.Should().Be(TrashReasonDto.Replaced);
        file.TrashedAt.Should().BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(5));
        file.ExpiresAt.Should().Be(file.TrashedAt.AddDays(30));
        File.Exists(_media.Combine("Band/Restore/cover.png")).Should().BeFalse();
        Directory.EnumerateFiles(_media.Combine(TrashFolder), "cover.png", SearchOption.AllDirectories)
            .Where(path => path.Replace('\\', '/').EndsWith("/Band/Restore/cover.png", StringComparison.Ordinal))
            .Select(File.ReadAllBytes).Should().ContainSingle().Which.Should().Equal(original);

        HttpResponseMessage restored = await _admin.PostAsync($"{FilesPath}/{file.Id}/restorations", null);

        restored.StatusCode.Should().Be(HttpStatusCode.NoContent, await restored.Content.ReadAsStringAsync());
        (await File.ReadAllBytesAsync(_media.Combine("Band/Restore/cover.png"))).Should().Equal(original);
        (await ListAsync()).Should().NotContain(entry => entry.Id == file.Id);
        await (await _admin.PostAsync($"{FilesPath}/{file.Id}/restorations", null))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "trash.file_not_found");
    }

    [Test]
    public async Task RestoreTrashedFile_AnotherFileAtTheOriginalPath_ReturnsConflictAndReplacesNothing()
    {
        TrashedFileDto file = await ReplaceCoverAsync("Taken");
        await File.WriteAllBytesAsync(_media.Combine("Band/Taken/cover.png"), [1, 2, 3]);

        await (await _admin.PostAsync($"{FilesPath}/{file.Id}/restorations", null))
            .ShouldBeProblemAsync(HttpStatusCode.Conflict, "trash.target_exists");

        (await File.ReadAllBytesAsync(_media.Combine("Band/Taken/cover.png"))).Should().Equal(1, 2, 3);
        (await ListAsync()).Should().Contain(entry => entry.Id == file.Id);
    }

    [Test]
    public async Task DeleteTrashedFile_ReplacedCover_IsGoneForGood()
    {
        TrashedFileDto file = await ReplaceCoverAsync("Delete");
        int count = (await SummaryAsync()).Count;

        HttpResponseMessage deleted = await _admin.DeleteAsync($"{FilesPath}/{file.Id}");

        deleted.StatusCode.Should().Be(HttpStatusCode.NoContent, await deleted.Content.ReadAsStringAsync());
        File.Exists(_media.Combine("Band/Delete/cover.png")).Should().BeFalse();
        (await SummaryAsync()).Count.Should().Be(count - 1);
        await (await _admin.DeleteAsync($"{FilesPath}/{file.Id}"))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "trash.file_not_found");
    }

    [Test]
    public async Task EmptyTrash_FilesInTheTrash_DeletesThemAll()
    {
        await ReplaceCoverAsync("Empty");
        TrashSummaryDto before = await SummaryAsync();
        before.Count.Should().BePositive();
        before.TotalSizeBytes.Should().BePositive();

        HttpResponseMessage response = await _admin.DeleteAsync(FilesPath);

        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        TrashEmptyResultDto result =
            (await response.Content.ReadFromJsonAsync<TrashEmptyResultDto>(HttpClientExtensions.JsonOptions))!;
        (result.DeletedCount, result.FailedCount).Should().Be((before.Count, 0));
        (await SummaryAsync()).Should().BeEquivalentTo(new { Count = 0, TotalSizeBytes = 0L });
        Directory.EnumerateFiles(_media.Path, "cover.png", SearchOption.AllDirectories)
            .Should().NotContain(path => path.Contains(TrashFolder, StringComparison.Ordinal));
    }

    [Test]
    public async Task TrashSettings_ShorterRetention_ChangesTheExpiryOfTheListedFiles()
    {
        (await _admin.GetJsonAsync<TrashSettingsDto>("/api/v1/settings/trash")).RetentionDays.Should().Be(30);
        TrashedFileDto file = await ReplaceCoverAsync("Settings");

        try
        {
            HttpResponseMessage response = await _admin.SendJsonAsync(
                "PATCH",
                "/api/v1/settings/trash",
                """{"retentionDays":7}""");

            response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
            (await response.Content.ReadFromJsonAsync<TrashSettingsDto>(HttpClientExtensions.JsonOptions))!
                .RetentionDays.Should().Be(7);
            (await ListAsync()).Single(entry => entry.Id == file.Id).ExpiresAt.Should().Be(file.TrashedAt.AddDays(7));
            (await SummaryAsync()).RetentionDays.Should().Be(7);
        }
        finally
        {
            await _admin.SendJsonAsync("PATCH", "/api/v1/settings/trash", """{"retentionDays":30}""");
        }
    }

    [TestCase(0)]
    [TestCase(366)]
    public async Task UpdateTrashSettings_RetentionOutOfRange_ReturnsTheLimits(int days)
    {
        HttpResponseMessage response = await _admin.SendJsonAsync(
            "PATCH",
            "/api/v1/settings/trash",
            $$"""{"retentionDays":{{days}}}""");

        ValidationErrorDto error = (await response.ShouldBeValidationProblemAsync()).Should().ContainSingle().Subject;
        (error.Field, error.Code, error.Min, error.Max)
            .Should().Be(("retentionDays", ValidationErrorCodeDto.OutOfRange, 1, 365));
        (await _admin.GetJsonAsync<TrashSettingsDto>("/api/v1/settings/trash")).RetentionDays.Should().Be(30);
    }

    [Test]
    public async Task TrashCleanupJob_FilesWithoutEntry_AreRecordedAndDeletedWhenTheirTimeRanOut()
    {
        string expired = _media.Combine($"{TrashFolder}/20200101T000000Z-0123abcd/Old/cover.jpg");
        string recent = _media.Combine($"{TrashFolder}/{RecentMove()}/New/cover.jpg");
        Directory.CreateDirectory(Path.GetDirectoryName(expired)!);
        Directory.CreateDirectory(Path.GetDirectoryName(recent)!);
        await File.WriteAllBytesAsync(expired, [1]);
        await File.WriteAllBytesAsync(recent, [2, 3]);

        HttpResponseMessage response = await _admin.PostAsync("/api/v1/jobs/trash-cleanup/runs", null);
        response.StatusCode.Should().Be(HttpStatusCode.Accepted, await response.Content.ReadAsStringAsync());
        JobRunDto queued = (await response.Content.ReadFromJsonAsync<JobRunDto>(HttpClientExtensions.JsonOptions))!;
        (await _admin.WaitForJobRunAsync("trash-cleanup", queued.Id)).Status.Should().Be(JobRunStatusDto.Succeeded);
        await _admin.WaitForJobsIdleAsync();

        File.Exists(expired).Should().BeFalse();
        File.Exists(recent).Should().BeTrue();
        IReadOnlyList<TrashedFileDto> files = await ListAsync();
        files.Should().NotContain(file => file.OriginalPath == "Old/cover.jpg");
        TrashedFileDto recorded = files.Should().ContainSingle(file => file.OriginalPath == "New/cover.jpg").Subject;
        (recorded.Reason, recorded.SizeBytes).Should().Be((TrashReasonDto.Unknown, 2L));
    }

    [Test]
    public async Task ListTrashedFiles_InvalidPaging_ReturnsTheErrorsByField()
    {
        IReadOnlyList<ValidationErrorDto> errors = await (await _admin.GetAsync($"{FilesPath}?limit=0&sort=name"))
            .ShouldBeValidationProblemAsync();

        errors.Select(error => error.Field).Should().BeEquivalentTo("limit", "sort");
    }

    private async Task<TrashedFileDto> ReplaceCoverAsync(string album)
    {
        PageDto<AlbumDto> albums = await _admin.GetJsonAsync<PageDto<AlbumDto>>("/api/v1/albums?limit=100");
        Guid id = albums.Items.Single(entry => entry.Title == album).Id;
        ByteArrayContent body = new(_png);
        body.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        HttpResponseMessage response = await _admin.PutAsync($"/api/v1/albums/{id}/cover", body);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        File.Exists(_media.Combine($"Band/{album}/cover.jpg")).Should().BeTrue();
        return (await ListAsync()).Should().ContainSingle(file => file.OriginalPath == $"Band/{album}/cover.png")
            .Subject;
    }

    private async Task<IReadOnlyList<TrashedFileDto>> ListAsync()
    {
        return (await _admin.GetJsonAsync<PageDto<TrashedFileDto>>($"{FilesPath}?limit=100")).Items;
    }

    private Task<TrashSummaryDto> SummaryAsync()
    {
        return _admin.GetJsonAsync<TrashSummaryDto>("/api/v1/trash/summary");
    }

    private static string RecentMove()
    {
        return DateTimeOffset.UtcNow.AddDays(-1).ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture)
            + "-89abcdef";
    }
}
