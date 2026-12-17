using System.Net;
using System.Net.Http.Json;
using AwesomeAssertions;
using WaveMP.Service.Dtos;
using WaveMP.Service.Tests.IntegrationTests.Extensions;
using WaveMP.Service.Tests.IntegrationTests.Waits;
using WaveMP.Testing.Files;
using WaveMP.Testing.Media;

namespace WaveMP.Service.Tests.IntegrationTests;

/// <summary>
/// The watched import folder end to end: files dropped into it go through the import pipeline in the background and
/// land in the library, files that are not imported go into its folder _failed; its state and its settings for admins.
/// </summary>
[TestFixture]
[Category("Integration")]
public class ImportFolderApiTests
{
    private const string FolderPath = "/api/v1/imports/folder";
    private const string SettingsPath = "/api/v1/settings/import-folder";

    private TemporaryDirectory _media = null!;
    private TemporaryDirectory _import = null!;
    private WaveMpWebApplicationFactory _factory = null!;
    private HttpClient _anonymous = null!;
    private HttpClient _admin = null!;
    private HttpClient _importer = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        _media = new TemporaryDirectory();
        _import = new TemporaryDirectory();
        _factory = new WaveMpWebApplicationFactory(
            "wavemp_tests_service_import_folder",
            freshDatabase: true,
            mediaPath: _media.Path,
            settings: new Dictionary<string, string?>
            {
                ["IMPORT_PATH"] = _import.Path,
                ["Imports:StartupDelay"] = "00:00:00",
                ["Imports:FolderSettleTime"] = "00:00:00.500",
            });
        _anonymous = _factory.CreateClient();
        _admin = await _factory.CreateAdminClientAsync();
        UserDto importer = await _admin.CreateUserAsync(new
        {
            name = $"Importer {HttpClientExtensions.Unique()}",
            canImportFiles = true,
        });
        _importer = _factory.CreateAuthorizedClient((await _anonymous.CreateSessionAsync(importer.Id)).Token);

        HttpResponseMessage settings = await _admin.SendJsonAsync(
            "PATCH",
            "/api/v1/settings/library",
            """{ "fileWatcherEnabled": false }""");
        settings.StatusCode.Should().Be(HttpStatusCode.OK, await settings.Content.ReadAsStringAsync());
    }

    [OneTimeTearDown]
    public async Task OneTimeTearDown()
    {
        _importer?.Dispose();
        _admin?.Dispose();
        _anonymous?.Dispose();
        await _factory.DeleteDatabaseAsync();
        await _factory.DisposeAsync();
        _import.Dispose();
        _media.Dispose();
    }

    private static IEnumerable<TestCaseData> Endpoints()
    {
        yield return new TestCaseData("GET", FolderPath).SetArgDisplayNames("GetImportFolder");
        yield return new TestCaseData("POST", $"{FolderPath}/checks").SetArgDisplayNames("CheckImportFolder");
        yield return new TestCaseData("GET", SettingsPath).SetArgDisplayNames("GetImportFolderSettings");
        yield return new TestCaseData("PATCH", SettingsPath).SetArgDisplayNames("UpdateImportFolderSettings");
    }

    [TestCaseSource(nameof(Endpoints))]
    public async Task Endpoints_WithoutSession_ReturnUnauthorized(string method, string path)
    {
        await (await _anonymous.SendJsonAsync(method, path, method == "PATCH" ? "{}" : null))
            .ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "auth.unauthorized");
    }

    [TestCaseSource(nameof(Endpoints))]
    public async Task Endpoints_AsProfileThatMayImport_ReturnForbidden(string method, string path)
    {
        await (await _importer.SendJsonAsync(method, path, method == "PATCH" ? "{}" : null))
            .ShouldBeProblemAsync(HttpStatusCode.Forbidden, "auth.forbidden");
    }

    [Test]
    public async Task DroppedFiles_AreImportedOrPutIntoFailed()
    {
        string folder = _import.CreateDirectory("Drop");
        await TestMediaGenerator.CreateAudioAsync(
            Path.Combine(folder, "song.mp3"),
            AudioFormat.Mp3,
            new TestTags { Title = "Dropped Song", Artist = "Drop Band", Album = "Drop Album", Track = "1" });
        TestMediaGenerator.CreateCorruptFile(Path.Combine(folder, "broken.flac"));
        await using DeviceHubClient hub = await ConnectAdminAsync();

        HttpResponseMessage check = await _admin.PostAsync($"{FolderPath}/checks", null);
        check.StatusCode.Should().Be(HttpStatusCode.Accepted);
        check.Headers.Location!.ToString().Should().EndWith(FolderPath);
        PageDto<ImportDto> page = await BackgroundWait.UntilAsync(
            () => _admin.GetJsonAsync<PageDto<ImportDto>>("/api/v1/imports?limit=100"),
            imports => imports.Items.Count(item => item.Origin == ImportOriginDto.Folder && item.CompletedAt != null)
                == 2,
            imports => string.Join(", ", imports.Items.Select(item => $"{item.FileName} {item.Status}")));

        ImportDto song = page.Items.Single(item => item.FileName == "song.mp3");
        ImportDto told = await hub.NextMatchingAsync<ImportDto>(
            DeviceHubClient.ImportChanged,
            changed => changed.Id == song.Id && changed.Status == ImportStatusDto.Imported);
        told.OriginPath.Should().Be("Drop/song.mp3", "admins are told about the files of the import folder");
        song.Status.Should().Be(ImportStatusDto.Imported);
        song.OriginPath.Should().Be("Drop/song.mp3");
        song.UserId.Should().BeNull();
        song.TargetPath.Should().Be("Drop Band/Drop Album/01 Dropped Song.mp3");
        File.Exists(_media.Combine("Drop Band/Drop Album/01 Dropped Song.mp3")).Should().BeTrue();
        ImportDto broken = page.Items.Single(item => item.FileName == "broken.flac");
        broken.Status.Should().Be(ImportStatusDto.Rejected);
        broken.ErrorCode.Should().Be(ImportErrorCodeDto.Unreadable);
        broken.FailedPath.Should().Be("_failed/Drop/broken.flac");
        File.Exists(_import.Combine("_failed/Drop/broken.flac.txt")).Should().BeTrue();
        Directory.Exists(folder).Should().BeFalse();

        ImportFolderStatusDto status = await _admin.GetJsonAsync<ImportFolderStatusDto>(FolderPath);
        status.Path.Should().Be(_import.Path);
        status.State.Should().Be(ImportFolderStateDto.Watching);
        status.WaitingCount.Should().Be(0);
        status.FailedCount.Should().Be(1);
        status.LastCheckedAt.Should().NotBeNull();
    }

    [Test]
    public async Task ImportFolderSettings_Changes_AreSavedAndShownInTheState()
    {
        ImportFolderSettingsDto defaults = await _admin.GetJsonAsync<ImportFolderSettingsDto>(SettingsPath);
        defaults.Enabled.Should().BeTrue();
        defaults.PollingIntervalSeconds.Should().Be(60);
        defaults.DuplicateHandling.Should().Be(ImportDuplicateHandlingDto.Review);

        try
        {
            HttpResponseMessage response = await _admin.SendJsonAsync(
                "PATCH",
                SettingsPath,
                """{"enabled":false,"pollingIntervalSeconds":300,"duplicateHandling":"Skip"}""");

            response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
            ImportFolderSettingsDto saved =
                (await response.Content.ReadFromJsonAsync<ImportFolderSettingsDto>(HttpClientExtensions.JsonOptions))!;
            saved.Enabled.Should().BeFalse();
            saved.PollingIntervalSeconds.Should().Be(300);
            saved.DuplicateHandling.Should().Be(ImportDuplicateHandlingDto.Skip);
            (await _admin.GetJsonAsync<ImportFolderStatusDto>(FolderPath)).State
                .Should().Be(ImportFolderStateDto.Disabled);
        }
        finally
        {
            await _admin.SendJsonAsync(
                "PATCH",
                SettingsPath,
                """{"enabled":true,"pollingIntervalSeconds":60,"duplicateHandling":"Review"}""");
        }
    }

    [TestCase(9)]
    [TestCase(3601)]
    public async Task UpdateImportFolderSettings_IntervalOutOfRange_ReturnsTheLimits(int seconds)
    {
        HttpResponseMessage response = await _admin.SendJsonAsync(
            "PATCH",
            SettingsPath,
            $$"""{"pollingIntervalSeconds":{{seconds}}}""");

        ValidationErrorDto error = (await response.ShouldBeValidationProblemAsync()).Should().ContainSingle().Subject;
        (error.Field, error.Code, error.Min, error.Max)
            .Should().Be(("pollingIntervalSeconds", ValidationErrorCodeDto.OutOfRange, 10, 3600));
    }

    [Test]
    public async Task UpdateImportFolderSettings_UnknownDuplicateHandling_IsRejected()
    {
        HttpResponseMessage response = await _admin.SendJsonAsync(
            "PATCH",
            SettingsPath,
            """{"duplicateHandling":"Merge"}""");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    private async Task<DeviceHubClient> ConnectAdminAsync()
    {
        var hub = DeviceHubClient.Create(_factory.Server, async () =>
        {
            HttpResponseMessage response = await _admin.PostAsync("/api/v1/me/device-hub-tickets", null);
            return (await response.Content.ReadFromJsonAsync<DeviceHubTicketDto>(
                HttpClientExtensions.JsonOptions))!.Ticket;
        });
        await hub.StartAsync();
        return hub;
    }
}
