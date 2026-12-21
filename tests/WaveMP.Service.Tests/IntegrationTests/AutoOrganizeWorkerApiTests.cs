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
/// Automatic organizing end to end: with a short delay the service moves the files of a song edited through the API
/// on its own, and the move appears in the log.
/// </summary>
[TestFixture]
[Category("Integration")]
public class AutoOrganizeWorkerApiTests
{
    private TemporaryDirectory _media = null!;
    private WaveMpWebApplicationFactory _factory = null!;
    private HttpClient _admin = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        _media = new TemporaryDirectory();
        await TestMediaGenerator.CreateAudioAsync(
            _media.Combine("Inbox/one.mp3"),
            AudioFormat.Mp3,
            new TestTags { Title = "One", Artist = "Band", AlbumArtist = "Band", Album = "Record", Track = "1" });
        _factory = new WaveMpWebApplicationFactory(
            "wavemp_tests_service_auto_organize_worker",
            freshDatabase: true,
            mediaPath: _media.Path,
            settings: new Dictionary<string, string?>
            {
                ["Organizing:AutomaticDelay"] = "00:00:00.200",
                ["Organizing:AutomaticStartupDelay"] = "00:00:00",
                ["Organizing:AutomaticRetryInterval"] = "00:00:00.500",
            });
        _admin = await _factory.CreateAdminClientAsync();
        (await _admin.SendJsonAsync("PATCH", "/api/v1/settings/library", """{ "fileWatcherEnabled": false }"""))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        HttpResponseMessage response = await _admin.PostAsync("/api/v1/scans", null);
        ScanDto queued = (await response.Content.ReadFromJsonAsync<ScanDto>(HttpClientExtensions.JsonOptions))!;
        (await _admin.WaitForScanAsync(queued.Id)).Status.Should().Be(JobRunStatusDto.Succeeded);
        await _admin.WaitForJobsIdleAsync();
    }

    [OneTimeTearDown]
    public async Task OneTimeTearDown()
    {
        _admin?.Dispose();
        await _factory.DeleteDatabaseAsync();
        await _factory.DisposeAsync();
        _media.Dispose();
    }

    [Test]
    public async Task UpdateTrackMetadata_WhileOn_MovesTheFilesAfterTheDelayAsAnUndoableOperation()
    {
        (await _admin.SendJsonAsync(
            "PATCH",
            "/api/v1/settings/organizing",
            """{ "automaticOrganizing": true }""")).StatusCode.Should().Be(HttpStatusCode.OK);
        TrackDto one = (await _admin.GetJsonAsync<PageDto<TrackDto>>("/api/v1/tracks")).Items.Single();

        (await _admin.SendJsonAsync("PATCH", $"/api/v1/tracks/{one.Id}/metadata", """{ "title": "First" }"""))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        OrganizeOperationDto? operation = await BackgroundWait.UntilAsync(
            async () => (await _admin.GetJsonAsync<PageDto<OrganizeOperationDto>>("/api/v1/organize/operations"))
                .Items.FirstOrDefault(item => item.Kind == OrganizeOperationKindDto.Automatic),
            item => item is { Status: OrganizeOperationStatusDto.Completed },
            item => $"automatic operation {item?.Status.ToString() ?? "missing"}");
        (operation!.DoneItems, operation.CanUndo).Should().Be((1, true));
        File.Exists(_media.Combine("Band/Record/01 First.mp3")).Should().BeTrue();
        File.Exists(_media.Combine("Inbox/one.mp3")).Should().BeFalse();
        // The song leaves the queue right after its operation completed.
        await BackgroundWait.UntilAsync(
            async () => (await _admin.GetJsonAsync<PageDto<AutoOrganizeQueueEntryDto>>(
                "/api/v1/organize/queued-songs")).Total,
            total => total == 0,
            total => $"{total} songs in the queue");
        (await _admin.GetJsonAsync<TrackDto>($"/api/v1/tracks/{one.Id}")).Title.Should().Be("First");
    }
}
