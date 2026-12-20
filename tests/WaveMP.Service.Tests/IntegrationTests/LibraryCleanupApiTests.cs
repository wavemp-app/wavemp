using System.Net;
using System.Net.Http.Json;
using AwesomeAssertions;
using WaveMP.Service.Dtos;
using WaveMP.Service.Tests.IntegrationTests.Extensions;
using WaveMP.Testing.Files;
using WaveMP.Testing.Media;

namespace WaveMP.Service.Tests.IntegrationTests;

/// <summary>
/// The clean-up of the library with synthetic media made by ffmpeg: an album with its cover, a second picture that is
/// no picture of the library, a booklet and an empty folder. The overview counts them, the pages list them and the
/// removal moves the selected files into the trash. The file watcher is off.
/// </summary>
[TestFixture]
[Category("Integration")]
public class LibraryCleanupApiTests
{
    private const string CleanupPath = "/api/v1/library-cleanup";
    private const string FilesPath = "/api/v1/library-cleanup/files";
    private const string RemovalsPath = "/api/v1/library-cleanup/removals";

    private TemporaryDirectory _media = null!;
    private WaveMpWebApplicationFactory _factory = null!;
    private HttpClient _anonymous = null!;
    private HttpClient _admin = null!;
    private HttpClient _listener = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        _media = new TemporaryDirectory();
        await TestMediaGenerator.CreateAudioAsync(
            _media.Combine("Band/Album/01 Song.mp3"),
            AudioFormat.Mp3,
            new TestTags { Artist = "Band", AlbumArtist = "Band", Album = "Album", Title = "Song" });
        await TestMediaGenerator.CreateImageAsync(_media.Combine("Band/Album/cover.png"), 60, 60);
        await TestMediaGenerator.CreateImageAsync(_media.Combine("Band/Album/folder.png"), 40, 40);
        await File.WriteAllBytesAsync(_media.Combine("Band/Album/booklet.pdf"), new byte[123]);
        _media.CreateDirectory("Band/Empty Album/CD1");

        _factory = new WaveMpWebApplicationFactory(
            "wavemp_tests_service_library_cleanup",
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
        yield return new TestCaseData("GET", CleanupPath).SetArgDisplayNames("GetLibraryCleanup");
        yield return new TestCaseData("GET", FilesPath + "?category=Cache").SetArgDisplayNames("ListFiles");
        yield return new TestCaseData("POST", RemovalsPath).SetArgDisplayNames("RemoveLibraryCleanupFiles");
    }

    [TestCaseSource(nameof(Endpoints))]
    public async Task Endpoints_WithoutSession_ReturnUnauthorized(string method, string path)
    {
        await (await _anonymous.SendJsonAsync(method, path, method == "POST" ? Body("Cache") : null))
            .ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "auth.unauthorized");
    }

    [TestCaseSource(nameof(Endpoints))]
    public async Task Endpoints_AsUser_ReturnForbidden(string method, string path)
    {
        await (await _listener.SendJsonAsync(method, path, method == "POST" ? Body("Cache") : null))
            .ShouldBeProblemAsync(HttpStatusCode.Forbidden, "auth.forbidden");
    }

    [Test]
    [Order(1)]
    public async Task GetLibraryCleanup_Library_CountsEveryCategoryAndSelectsAllButUnknownFiles()
    {
        LibraryCleanupDto cleanup = await _admin.GetJsonAsync<LibraryCleanupDto>(CleanupPath);

        cleanup.Categories.Select(category => category.Category).Should().Equal(
            Enum.GetValues<LibraryCleanupCategoryDto>());
        LibraryCleanupCategorySummaryDto pictures = Category(cleanup, LibraryCleanupCategoryDto.UnusedPictures);
        pictures.FileCount.Should().Be(1);
        pictures.TotalSizeBytes.Should().Be(new FileInfo(_media.Combine("Band/Album/folder.png")).Length);
        pictures.IsPreselected.Should().BeTrue();
        pictures.Removals.Should().Equal(LibraryCleanupRemovalDto.Trash);
        LibraryCleanupCategorySummaryDto unknown = Category(cleanup, LibraryCleanupCategoryDto.UnknownFiles);
        (unknown.FileCount, unknown.TotalSizeBytes, unknown.IsPreselected).Should().Be((1, 123L, false));
        Category(cleanup, LibraryCleanupCategoryDto.EmptyFolders).FileCount.Should().Be(2);
        cleanup.FileCount.Should().Be(cleanup.Categories.Sum(category => category.FileCount));
        cleanup.CheckedAt.Should().BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(5));
    }

    [Test]
    [Order(2)]
    public async Task ListLibraryCleanupFiles_Category_ListsItsFilesPageByPage()
    {
        PageDto<LibraryCleanupFileDto> pictures = await _admin.GetJsonAsync<PageDto<LibraryCleanupFileDto>>(
            FilesPath + "?category=UnusedPictures");
        PageDto<LibraryCleanupFileDto> folders = await _admin.GetJsonAsync<PageDto<LibraryCleanupFileDto>>(
            FilesPath + "?category=EmptyFolders&offset=1&limit=1");

        LibraryCleanupFileDto picture = pictures.Items.Should().ContainSingle().Subject;
        (picture.Path, picture.Removal).Should().Be(("Band/Album/folder.png", LibraryCleanupRemovalDto.Trash));
        picture.SourceName.Should().NotBeNullOrWhiteSpace();
        picture.SourceId.Should().NotBeNull();
        (folders.Total, folders.Items.Single().Path).Should().Be((2, "Band/Empty Album"));
    }

    [Test]
    public async Task ListLibraryCleanupFiles_MissingOrUnknownCategory_ReturnsValidationProblem()
    {
        await (await _admin.GetAsync(FilesPath)).ShouldBeValidationProblemAsync();
        await (await _admin.GetAsync(FilesPath + "?category=Everything")).ShouldBeValidationProblemAsync();
    }

    [Test]
    public async Task RemoveLibraryCleanupFiles_NoOrUnknownCategory_ReturnsValidationProblem()
    {
        await (await _admin.SendJsonAsync("POST", RemovalsPath, """{ "categories": [] }"""))
            .ShouldBeValidationProblemAsync();
        await (await _admin.SendJsonAsync("POST", RemovalsPath, Body("Everything")))
            .ShouldBeValidationProblemAsync();
    }

    [Test]
    [Order(3)]
    public async Task RemoveLibraryCleanupFiles_SelectedCategories_MovesTheFilesIntoTheTrashAndKeepsTheRest()
    {
        HttpResponseMessage response = await _admin.SendJsonAsync(
            "POST",
            RemovalsPath,
            Body("UnusedPictures", "EmptyFolders"));

        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        LibraryCleanupResultDto result =
            (await response.Content.ReadFromJsonAsync<LibraryCleanupResultDto>(HttpClientExtensions.JsonOptions))!;
        result.Categories.Select(category => (category.Category, category.RemovedCount, category.FailedCount))
            .Should().Equal(
                (LibraryCleanupCategoryDto.UnusedPictures, 1, 0),
                (LibraryCleanupCategoryDto.EmptyFolders, 2, 0));
        (result.RemovedCount, result.FailedCount).Should().Be((3, 0));
        File.Exists(_media.Combine("Band/Album/folder.png")).Should().BeFalse();
        File.Exists(_media.Combine("Band/Album/cover.png")).Should().BeTrue();
        File.Exists(_media.Combine("Band/Album/booklet.pdf")).Should().BeTrue();
        Directory.Exists(_media.Combine("Band/Empty Album")).Should().BeFalse();

        PageDto<TrashedFileDto> trash = await _admin.GetJsonAsync<PageDto<TrashedFileDto>>("/api/v1/trash/files");
        trash.Items.Should().ContainSingle().Which.Should().Match<TrashedFileDto>(file =>
            file.OriginalPath == "Band/Album/folder.png" && file.Reason == TrashReasonDto.CleanedUp);
        LibraryCleanupDto after = await _admin.GetJsonAsync<LibraryCleanupDto>(CleanupPath);
        Category(after, LibraryCleanupCategoryDto.UnusedPictures).FileCount.Should().Be(0);
        Category(after, LibraryCleanupCategoryDto.EmptyFolders).FileCount.Should().Be(0);
        Category(after, LibraryCleanupCategoryDto.UnknownFiles).FileCount.Should().Be(1);
    }

    private static LibraryCleanupCategorySummaryDto Category(
        LibraryCleanupDto cleanup,
        LibraryCleanupCategoryDto category)
    {
        return cleanup.Categories.Single(entry => entry.Category == category);
    }

    private static string Body(params string[] categories)
    {
        return $$"""{ "categories": [{{string.Join(", ", categories.Select(category => $"\"{category}\""))}}] }""";
    }
}
