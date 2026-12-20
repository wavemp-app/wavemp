using System.Net;
using System.Net.Http.Json;
using AwesomeAssertions;
using WaveMP.Service.Dtos;
using WaveMP.Service.Tests.IntegrationTests.Extensions;
using WaveMP.Testing.Files;
using WaveMP.Testing.Media;

namespace WaveMP.Service.Tests.IntegrationTests;

/// <summary>
/// Copy-protected files through the API, with synthetic files that carry the marker of a protection (nothing is
/// encrypted): the scan marks them, no song plays them, the review area lists them and the library check names them.
/// The file watcher is off, so only the API changes the library.
/// </summary>
[TestFixture]
[Category("Integration")]
[NonParallelizable]
public class ProtectedFilesApiTests
{
    private TemporaryDirectory _media = null!;
    private WaveMpWebApplicationFactory _factory = null!;
    private HttpClient _anonymous = null!;
    private HttpClient _admin = null!;
    private HttpClient _user = null!;
    private ScanDto _scan = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        _media = new TemporaryDirectory();
        await TestMediaGenerator.CreateProtectedAudioAsync(
            _media.Combine("Band/Album/01 Bought.m4p"),
            new TestTags { Title = "Bought", Artist = "Band", Album = "Album" });
        await TestMediaGenerator.CreateProtectedAudioAsync(_media.Combine("Band/Album/02 Twice.m4p"));
        await TestMediaGenerator.CreateAudioAsync(
            _media.Combine("Band/Album/02 Twice.mp3"),
            AudioFormat.Mp3,
            new TestTags { Title = "Twice", Artist = "Band", Album = "Album" });
        TestMediaGenerator.CreateFlacWithoutAudio(_media.Combine("Band/Broken.flac"));

        _factory = new WaveMpWebApplicationFactory(
            "wavemp_tests_service_protected_files",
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

        // The scan starts the library check; WaitForScanAsync waits for the jobs it started.
        HttpResponseMessage response = await _admin.PostAsync("/api/v1/scans", null);
        ScanDto queued = (await response.Content.ReadFromJsonAsync<ScanDto>(HttpClientExtensions.JsonOptions))!;
        _scan = await _admin.WaitForScanAsync(queued.Id);
        _scan.Status.Should().Be(JobRunStatusDto.Succeeded);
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
    public async Task ListProtectedFiles_WithoutTokenOrAsUser_IsRejected()
    {
        const string Path = "/api/v1/protected-files";
        await (await _anonymous.GetAsync(Path)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "auth.unauthorized");
        await (await _user.GetAsync(Path)).ShouldBeProblemAsync(HttpStatusCode.Forbidden, "auth.forbidden");
    }

    [Test]
    public async Task ListProtectedFiles_AfterTheScan_ListsTheProtectedFilesWithTheirSongs()
    {
        PageDto<ProtectedFileDto> page = await _admin.GetJsonAsync<PageDto<ProtectedFileDto>>(
            "/api/v1/protected-files");

        page.Total.Should().Be(2);
        page.Items.Select(file => file.RelativePath)
            .Should().Equal("Band/Album/01 Bought.m4p", "Band/Album/02 Twice.m4p");
        ProtectedFileDto alone = page.Items[0];
        (alone.Kind, alone.DirectoryPath, alone.FileName, alone.Title, alone.Artist, alone.TrackId)
            .Should().Be((MediaFileKindDto.Audio, "Band/Album", "01 Bought.m4p", "Bought", "Band", (Guid?)null));
        alone.SourceName.Should().NotBeNullOrEmpty();
        alone.SizeBytes.Should().BePositive();
        ProtectedFileDto withSong = page.Items[1];
        withSong.TrackId.Should().NotBeNull();
        withSong.TrackTitle.Should().Be("Twice");
    }

    [Test]
    public async Task ListProtectedFiles_Paged_ReturnsOnePage()
    {
        PageDto<ProtectedFileDto> page = await _admin.GetJsonAsync<PageDto<ProtectedFileDto>>(
            "/api/v1/protected-files?offset=1&limit=1");

        (page.Offset, page.Limit, page.Total).Should().Be((1, 1, 2));
        page.Items.Should().ContainSingle().Which.FileName.Should().Be("02 Twice.m4p");
    }

    [Test]
    public async Task ListProtectedFiles_InvalidLimit_IsAValidationProblem()
    {
        await (await _admin.GetAsync("/api/v1/protected-files?limit=0")).ShouldBeValidationProblemAsync();
    }

    [Test]
    public async Task Scan_ProtectedFiles_AreReportedAndNoSongPlaysThem()
    {
        _scan.Issues.Select(issue => (issue.Path, issue.Code)).Should().BeEquivalentTo(
        [
            ("Band/Album/01 Bought.m4p", ScanIssueCodeDto.FileProtected),
            ("Band/Album/02 Twice.m4p", ScanIssueCodeDto.FileProtected),
            ("Band/Broken.flac", ScanIssueCodeDto.FileUnreadable),
        ]);

        PageDto<TrackDto> tracks = await _admin.GetJsonAsync<PageDto<TrackDto>>("/api/v1/tracks?limit=100");
        tracks.Items.Select(track => track.Title).Should().BeEquivalentTo("Twice", "Broken");
        Guid twice = tracks.Items.Single(track => track.Title == "Twice").Id;
        PageDto<MediaFileDto> files = await _admin.GetJsonAsync<PageDto<MediaFileDto>>(
            $"/api/v1/tracks/{twice}/files?limit=100");
        files.Items.Select(file => (file.FileName, file.IsPrimary, file.Issue)).Should().BeEquivalentTo(
        [
            ("02 Twice.m4p", false, (ScanIssueCodeDto?)ScanIssueCodeDto.FileProtected),
            ("02 Twice.mp3", true, (ScanIssueCodeDto?)null),
        ]);
    }

    [Test]
    public async Task ListLibraryIssues_ProtectedAndUndecodableFiles_AreFilesThatCannotBeRead()
    {
        PageDto<LibraryIssueDto> page = await _admin.GetJsonAsync<PageDto<LibraryIssueDto>>(
            "/api/v1/library/issues?type=UnreadableFile&limit=100");

        page.Items.Select(issue => (issue.FileIssue, issue.Track?.Title)).Should().BeEquivalentTo(
        [
            ((ScanIssueCodeDto?)ScanIssueCodeDto.FileProtected, (string?)null),
            (ScanIssueCodeDto.FileProtected, "Twice"),
            (ScanIssueCodeDto.FileUnreadable, "Broken"),
        ]);
    }
}
