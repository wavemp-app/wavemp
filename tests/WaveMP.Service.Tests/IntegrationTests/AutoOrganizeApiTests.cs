using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WaveMP.Core.Streaming.Usages;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;
using WaveMP.Service.Dtos;
using WaveMP.Service.Tests.IntegrationTests.Extensions;
using WaveMP.Testing.Files;
using WaveMP.Testing.Media;

namespace WaveMP.Service.Tests.IntegrationTests;

/// <summary>
/// The triggers of automatic organizing through the API: changes made in WaveMP queue the changed songs while the
/// setting is on. The delay is an hour here, so nothing moves while the tests look at the queue.
/// </summary>
[TestFixture]
[Category("Integration")]
public class AutoOrganizeApiTests
{
    private const string QueuePath = "/api/v1/organize/queued-songs";
    private const string SettingsPath = "/api/v1/settings/organizing";

    private static readonly TestTags _record = new() { Artist = "Band", AlbumArtist = "Band", Album = "Record" };

    private TemporaryDirectory _media = null!;
    private WaveMpWebApplicationFactory _factory = null!;
    private HttpClient _anonymous = null!;
    private HttpClient _admin = null!;
    private HttpClient _user = null!;
    private IReadOnlyList<TrackDto> _tracks = null!;
    private byte[] _png = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        _media = new TemporaryDirectory();
        await AudioAsync("Inbox/one.mp3", _record with { Title = "One", Track = "1" });
        await AudioAsync("Inbox/two.mp3", _record with { Title = "Two", Track = "2" });
        await AudioAsync("Inbox/three.mp3", new TestTags { Title = "Three", Artist = "Solo" });
        using (TemporaryDirectory upload = new())
        {
            await TestMediaGenerator.CreateImageAsync(upload.Combine("cover.png"), 64, 64);
            _png = await File.ReadAllBytesAsync(upload.Combine("cover.png"));
        }

        _factory = new WaveMpWebApplicationFactory(
            "wavemp_tests_service_auto_organize",
            freshDatabase: true,
            mediaPath: _media.Path,
            settings: new Dictionary<string, string?> { ["Organizing:AutomaticDelay"] = "01:00:00" });
        _anonymous = _factory.CreateClient();
        _admin = await _factory.CreateAdminClientAsync();
        UserDto user = await _admin.CreateUserAsync(new { name = $"Listener {HttpClientExtensions.Unique()}" });
        CreatedSessionDto session = await _anonymous.CreateSessionAsync(user.Id);
        _user = _factory.CreateAuthorizedClient(session.Token);

        (await _admin.SendJsonAsync("PATCH", "/api/v1/settings/library", """{ "fileWatcherEnabled": false }"""))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        HttpResponseMessage response = await _admin.PostAsync("/api/v1/scans", null);
        ScanDto queued = (await response.Content.ReadFromJsonAsync<ScanDto>(HttpClientExtensions.JsonOptions))!;
        (await _admin.WaitForScanAsync(queued.Id)).Status.Should().Be(JobRunStatusDto.Succeeded);
        _tracks = (await _admin.GetJsonAsync<PageDto<TrackDto>>("/api/v1/tracks?limit=100")).Items;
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

    [SetUp]
    public async Task SetUp()
    {
        await SetAutomaticAsync(true);
        (await _admin.DeleteAsync(QueuePath)).StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task ListAutoOrganizeQueue_WithoutAdmin_IsRejected()
    {
        await (await _anonymous.GetAsync(QueuePath)).ShouldBeProblemAsync(
            HttpStatusCode.Unauthorized,
            "auth.unauthorized");
        await (await _user.GetAsync(QueuePath)).ShouldBeProblemAsync(HttpStatusCode.Forbidden, "auth.forbidden");
        await (await _user.DeleteAsync(QueuePath)).ShouldBeProblemAsync(HttpStatusCode.Forbidden, "auth.forbidden");
    }

    [Test]
    public async Task UpdateOrganizingSettings_AutomaticOrganizing_IsSavedAndOffByDefault()
    {
        await SetAutomaticAsync(false);
        (await _admin.GetJsonAsync<OrganizingSettingsDto>(SettingsPath)).AutomaticOrganizing.Should().BeFalse();

        await SetAutomaticAsync(true);

        OrganizingSettingsDto settings = await _admin.GetJsonAsync<OrganizingSettingsDto>(SettingsPath);
        (settings.AutomaticOrganizing, settings.LayoutTemplate)
            .Should().Be((true, "{AlbumArtist}/{Album}/{TrackNumber:00} {Title}"));
    }

    [Test]
    public async Task UpdateTrackMetadata_WhileOn_QueuesTheSongWithTheDelay()
    {
        TrackDto one = Track("One");

        (await _admin.SendJsonAsync("PATCH", $"/api/v1/tracks/{one.Id}/metadata", """{ "genre": "Pop" }"""))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        AutoOrganizeQueueEntryDto entry = (await QueueAsync()).Single();
        (entry.TrackId, entry.Title, entry.Artist?.Name, entry.SourceName.Length > 0)
            .Should().Be((one.Id, "One", "Band", true));
        (entry.DirectoryPath, entry.BaseName, entry.Trigger, entry.Wait)
            .Should().Be(("Inbox", "one", AutoOrganizeTriggerDto.MetadataEdit, AutoOrganizeWaitDto.Delay));
        (entry.DueAt - entry.ChangedAt).Should().Be(TimeSpan.FromHours(1));
        entry.CheckedAt.Should().BeNull();
        File.Exists(_media.Combine("Inbox/one.mp3")).Should().BeTrue("nothing moves before the delay is over");
    }

    [Test]
    public async Task UpdateTrackMetadata_WhileOff_QueuesNothing()
    {
        await SetAutomaticAsync(false);

        (await _admin.SendJsonAsync("PATCH", $"/api/v1/tracks/{Track("One").Id}/metadata", """{ "genre": "Rock" }"""))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        (await QueueAsync()).Should().BeEmpty();
    }

    [Test]
    public async Task UpdateTrackMetadata_ThatFails_QueuesNothing()
    {
        (await _admin.SendJsonAsync("PATCH", $"/api/v1/tracks/{Guid.NewGuid()}/metadata", """{ "genre": "Pop" }"""))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);

        (await QueueAsync()).Should().BeEmpty();
    }

    [Test]
    public async Task UpdateTrackMetadataBatch_QueuesTheWrittenSongs()
    {
        HttpResponseMessage response = await _admin.SendJsonAsync(
            "POST",
            "/api/v1/track-metadata/batch",
            $$"""{ "trackIds": ["{{Track("One").Id}}", "{{Track("Three").Id}}"], "changes": { "year": 2001 } }""");

        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        (await QueueAsync()).Select(entry => (entry.Title, entry.Trigger)).Should().BeEquivalentTo(
        [
            ("One", AutoOrganizeTriggerDto.MetadataEdit),
            ("Three", AutoOrganizeTriggerDto.MetadataEdit),
        ]);
    }

    [Test]
    public async Task SetTrackCover_QueuesTheSong_SetAlbumCover_QueuesTheSongsOfTheAlbum()
    {
        (await _admin.PutAsync($"/api/v1/tracks/{Track("Three").Id}/cover", Picture()))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        (await QueueAsync()).Select(entry => (entry.Title, entry.Trigger))
            .Should().Equal(("Three", AutoOrganizeTriggerDto.Cover));

        (await _admin.PutAsync($"/api/v1/albums/{Track("One").Album!.Id}/cover", Picture()))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        (await QueueAsync()).Select(entry => entry.Title).Should().BeEquivalentTo("One", "Two", "Three");
    }

    [Test]
    public async Task ApplyTrackOnlineMetadata_QueuesTheSong()
    {
        (await _admin.SendJsonAsync("PATCH", "/api/v1/settings/online-metadata", """{ "enabled": true }"""))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        try
        {
            HttpResponseMessage response = await _admin.SendJsonAsync(
                "POST",
                $"/api/v1/tracks/{Track("Two").Id}/online-metadata",
                """{ "tags": { "genre": "Jazz" } }""");

            response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
            (await QueueAsync()).Select(entry => (entry.Title, entry.Trigger))
                .Should().Equal(("Two", AutoOrganizeTriggerDto.OnlineMetadata));
        }
        finally
        {
            await _admin.SendJsonAsync("PATCH", "/api/v1/settings/online-metadata", """{ "enabled": false }""");
        }
    }

    [Test]
    public async Task SetTrackReview_Reviewed_QueuesTheSong_Unreviewed_QueuesNothing()
    {
        string path = $"/api/v1/tracks/{Track("Three").Id}/review";

        (await _admin.SendJsonAsync("PUT", path, """{ "status": "Unreviewed" }""")).StatusCode
            .Should().Be(HttpStatusCode.OK);
        (await QueueAsync()).Should().BeEmpty();

        (await _admin.SendJsonAsync("PUT", path, """{ "status": "Reviewed" }""")).StatusCode
            .Should().Be(HttpStatusCode.OK);
        (await QueueAsync()).Select(entry => (entry.Title, entry.Trigger))
            .Should().Equal(("Three", AutoOrganizeTriggerDto.Review));
        await _admin.SendJsonAsync("PUT", path, """{ "status": "Unreviewed" }""");
    }

    [Test]
    public async Task UpdateTrackReviews_Reviewed_QueuesTheSongs()
    {
        string ids = $"\"{Track("One").Id}\", \"{Track("Two").Id}\"";

        (await _admin.SendJsonAsync(
            "POST",
            "/api/v1/track-reviews/batch",
            $$"""{ "trackIds": [{{ids}}], "status": "Reviewed" }""")).StatusCode.Should().Be(HttpStatusCode.OK);

        (await QueueAsync()).Select(entry => (entry.Title, entry.Trigger)).Should().BeEquivalentTo(
        [
            ("One", AutoOrganizeTriggerDto.Review),
            ("Two", AutoOrganizeTriggerDto.Review),
        ]);
        await _admin.SendJsonAsync(
            "POST",
            "/api/v1/track-reviews/batch",
            $$"""{ "trackIds": [{{ids}}], "status": "Unreviewed" }""");
    }

    [Test]
    public async Task UpdateOrganizingSettings_NewTemplate_QueuesNothing()
    {
        try
        {
            (await _admin.SendJsonAsync("PATCH", SettingsPath, """{ "layoutTemplate": "{Artist} - {Title}" }"""))
                .StatusCode.Should().Be(HttpStatusCode.OK);

            (await QueueAsync()).Should().BeEmpty();
        }
        finally
        {
            await _admin.SendJsonAsync(
                "PATCH",
                SettingsPath,
                """{ "layoutTemplate": "{AlbumArtist}/{Album}/{TrackNumber:00} {Title}" }""");
            await _admin.WaitForJobsIdleAsync();
        }
    }

    [Test]
    public async Task ClearAutoOrganizeQueue_WhileOff_EmptiesTheQueueAndListsTheSongsAsSwitchedOffBefore()
    {
        await _admin.SendJsonAsync("PATCH", $"/api/v1/tracks/{Track("Two").Id}/metadata", """{ "genre": "Pop" }""");
        await SetAutomaticAsync(false);

        (await QueueAsync()).Single().Wait.Should().Be(AutoOrganizeWaitDto.Disabled);

        (await _admin.DeleteAsync(QueuePath)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await QueueAsync()).Should().BeEmpty();
    }

    [Test]
    public async Task StreamTrack_RegistersTheSongAsStreamedWhileAndShortlyAfterItIsSent()
    {
        TrackDto two = Track("Two");
        TrackPlaybackDto playback = await _user.GetJsonAsync<TrackPlaybackDto>(
            $"/api/v1/tracks/{two.Id}/playback?audioFormats=Mp3");

        (await _user.GetAsync(playback.StreamUrl)).StatusCode.Should().Be(HttpStatusCode.OK);

        _factory.Services.GetRequiredService<TrackStreamRegistry>().IsInUse(two.Id).Should().BeTrue();
        _factory.Services.GetRequiredService<TrackStreamRegistry>().IsInUse(Track("One").Id).Should().BeFalse();
    }

    [Test]
    public async Task ListLibraryIssues_AConflictOfAutomaticOrganizing_IsListedWithItsCodeAndTheOrganizePage()
    {
        Guid trackId = Track("Three").Id;
        await using (AsyncServiceScope scope = _factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<IAutoOrganizeRepository>().RecordConflictsAsync(
                new Dictionary<Guid, OrganizeConflict> { [trackId] = OrganizeConflict.TargetExists },
                DateTimeOffset.UtcNow);
        }

        try
        {
            PageDto<LibraryIssueDto> issues = await _admin.GetJsonAsync<PageDto<LibraryIssueDto>>(
                "/api/v1/library/issues?type=OrganizeConflict");

            LibraryIssueDto issue = issues.Items.Single();
            (issue.Type, issue.Track!.Id, issue.OrganizeConflict)
                .Should().Be((LibraryIssueTypeDto.OrganizeConflict, trackId, OrganizeConflictDto.TargetExists));
            issue.Fixes.First().Should().Be(LibraryIssueFixDto.OpenOrganize);
        }
        finally
        {
            await using AsyncServiceScope scope = _factory.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IAutoOrganizeRepository>().ClearConflictsAsync([trackId]);
        }
    }

    private async Task SetAutomaticAsync(bool enabled)
    {
        HttpResponseMessage response = await _admin.SendJsonAsync(
            "PATCH",
            SettingsPath,
            $$"""{ "automaticOrganizing": {{(enabled ? "true" : "false")}} }""");
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        (await response.Content.ReadFromJsonAsync<OrganizingSettingsDto>(HttpClientExtensions.JsonOptions))!
            .AutomaticOrganizing.Should().Be(enabled);
    }

    private async Task<IReadOnlyList<AutoOrganizeQueueEntryDto>> QueueAsync()
    {
        return (await _admin.GetJsonAsync<PageDto<AutoOrganizeQueueEntryDto>>($"{QueuePath}?limit=100")).Items;
    }

    private TrackDto Track(string title)
    {
        return _tracks.Single(track => track.Title == title);
    }

    private ByteArrayContent Picture()
    {
        ByteArrayContent body = new(_png);
        body.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        return body;
    }

    private Task AudioAsync(string path, TestTags tags)
    {
        return TestMediaGenerator.CreateAudioAsync(_media.Combine(path), AudioFormat.Mp3, tags);
    }
}
