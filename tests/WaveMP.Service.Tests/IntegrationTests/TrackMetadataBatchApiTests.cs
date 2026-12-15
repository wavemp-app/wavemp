using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WaveMP.Data;
using WaveMP.Service.Dtos;
using WaveMP.Service.Tests.IntegrationTests.Extensions;
using WaveMP.Testing.Files;
using WaveMP.Testing.Media;

namespace WaveMP.Service.Tests.IntegrationTests;

/// <summary>
/// The metadata editor of several tracks through the API, on a library of synthetic media. Every test changes only
/// the files of its own folder; the file watcher is off, so only the API changes the library.
/// </summary>
[TestFixture]
[Category("Integration")]
public class TrackMetadataBatchApiTests
{
    private const string PreviewUrl = "/api/v1/track-metadata/batch/preview";
    private const string UpdateUrl = "/api/v1/track-metadata/batch";

    private TemporaryDirectory _media = null!;
    private WaveMpWebApplicationFactory _factory = null!;
    private HttpClient _anonymous = null!;
    private HttpClient _admin = null!;
    private HttpClient _user = null!;
    private IReadOnlyList<TrackDto> _tracks = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        _media = new TemporaryDirectory();
        var preview = new TestTags { Artist = "Band", Album = "Preview Album", Genre = "Rock" };
        await AudioAsync("Preview/01 - Alpha.mp3", preview with { Title = "Alpha", Track = "1", Date = "2001" });
        await AudioAsync("Preview/02 - Beta.mp3", preview with { Title = "Beta", Track = "2", Date = "2002" });
        await TestMediaGenerator.CreateAudioAsync(
            _media.Combine("Preview/03 - Gamma.flac"),
            AudioFormat.Flac,
            preview with { Title = "Gamma", Track = "3", Date = "2001" });
        await VideoAsync("Preview/Preview Clip.mp4", "Preview Clip");
        await AudioAsync("Preview/Preview Locked.mp3", preview with { Title = "Preview Locked", Date = "2001" });

        var update = new TestTags { Artist = "Band", Album = "Update Album", Genre = "Rock" };
        await AudioAsync("Update/01 - Uno.mp3", update with { Title = "Uno", Track = "1", Date = "2001" });
        await AudioAsync("Update/02 - Dos.mp3", update with { Title = "Dos", Track = "2", Date = "2002" });
        await AudioAsync("Update/03 - Tres.mp3", update with { Title = "Tres", Track = "3", Date = "2001" });
        await VideoAsync("Update/Update Clip.mp4", "Update Clip");
        await AudioAsync("Update/Update Locked.mp3", update with { Title = "Update Locked" });

        await AudioAsync("Same/Same One.mp3", new TestTags { Title = "Same One", Genre = "Pop" });
        await AudioAsync("Same/Same Two.mp3", new TestTags { Title = "Same Two", Genre = "Jazz" });
        await AudioAsync("Cover/Red.mp3", new TestTags { Title = "Red", Album = "Colors" });
        await AudioAsync("Cover/Blue.mp3", new TestTags { Title = "Blue", Album = "Colors" });
        await AudioAsync("Rejected/Kept.mp3", new TestTags { Title = "Kept", Genre = "Folk" });
        File.SetAttributes(_media.Combine("Preview/Preview Locked.mp3"), FileAttributes.ReadOnly);
        File.SetAttributes(_media.Combine("Update/Update Locked.mp3"), FileAttributes.ReadOnly);

        _factory = new WaveMpWebApplicationFactory(
            "wavemp_tests_service_track_metadata_batch",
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

        HttpResponseMessage response = await _admin.PostAsync("/api/v1/scans", null);
        ScanDto queued = (await response.Content.ReadFromJsonAsync<ScanDto>(HttpClientExtensions.JsonOptions))!;
        ScanDto scan = await _admin.WaitForScanAsync(queued.Id);
        scan.Status.Should().Be(JobRunStatusDto.Succeeded);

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

    [TestCase(PreviewUrl)]
    [TestCase(UpdateUrl)]
    public async Task Batch_WithoutToken_ReturnsUnauthorized(string url)
    {
        HttpResponseMessage response = await _anonymous.SendJsonAsync("POST", url, Body(["Alpha"], "{}"));

        await response.ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "auth.unauthorized");
    }

    [TestCase(PreviewUrl)]
    [TestCase(UpdateUrl)]
    public async Task Batch_AsUser_ReturnsForbidden(string url)
    {
        HttpResponseMessage response = await _user.SendJsonAsync(
            "POST",
            url,
            Body(["Alpha"], """{ "genre": "Hacked" }"""));

        await response.ShouldBeProblemAsync(HttpStatusCode.Forbidden, "auth.forbidden");
    }

    [TestCase(PreviewUrl)]
    [TestCase(UpdateUrl)]
    public async Task Batch_WithoutTracks_ReturnsBadRequest(string url)
    {
        HttpResponseMessage response = await _admin.SendJsonAsync("POST", url, """{ "trackIds": [] }""");

        await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "request.invalid");
    }

    [Test]
    public async Task PreviewTrackMetadataBatch_WithoutChanges_ReturnsTheSharedAndDifferentValues()
    {
        TrackMetadataBatchPreviewDto preview = await PreviewAsync(Body(["Alpha", "Beta", "Gamma"], null));

        preview.TrackCount.Should().Be(3);
        preview.EditableCount.Should().Be(3);
        preview.ChangedTrackCount.Should().Be(0);
        preview.Changes.Should().BeEmpty();
        preview.Values.Album.Should().BeEquivalentTo(
            new { State = MetadataValueStateDto.Same, Value = "Preview Album" });
        preview.Values.Genre.Should().BeEquivalentTo(new { State = MetadataValueStateDto.Same, Value = "Rock" });
        preview.Values.Year.Should().BeEquivalentTo(
            new { State = MetadataValueStateDto.Different, Value = (int?)null });
        preview.Values.Mood.Should().BeEquivalentTo(new { State = MetadataValueStateDto.Same, Value = (string?)null });
        preview.Values.Artists.State.Should().Be(MetadataValueStateDto.Same);
        preview.Values.Artists.Artists.Should().BeEquivalentTo([new { Name = "Band", Role = ArtistRoleDto.Main }]);
        preview.Tracks.Select(track => (track.Title, track.TrackNumber))
            .Should().Equal(("Alpha", 1), ("Beta", 2), ("Gamma", 3));
    }

    [Test]
    public async Task PreviewTrackMetadataBatch_WithChanges_CountsTheTracksEachFieldChanges()
    {
        TrackMetadataBatchPreviewDto preview = await PreviewAsync(Body(
            ["Gamma", "Preview Clip", "Alpha", "Preview Locked", "Beta"],
            """{ "year": 2001, "genre": "Jazz" }""",
            """, "numberInSelectionOrder": true, "setCover": true"""));

        (preview.TrackCount, preview.EditableCount, preview.NoAudioCount, preview.NotWritableCount)
            .Should().Be((5, 3, 1, 1));
        preview.Changes.Select(change => (change.Field, change.TrackCount)).Should().Equal(
            (TrackMetadataBatchFieldDto.Year, 1),
            (TrackMetadataBatchFieldDto.TrackNumber, 3),
            (TrackMetadataBatchFieldDto.Genre, 3),
            (TrackMetadataBatchFieldDto.Cover, 5));
        preview.Tracks.Select(track => (track.Title, track.TrackNumber)).Should().Equal(
            ("Gamma", 1),
            ("Preview Clip", 2),
            ("Alpha", 3),
            ("Preview Locked", 4),
            ("Beta", 5));
        preview.Tracks.Single(track => track.Title == "Beta").ChangedFields.Should().Equal(
            TrackMetadataBatchFieldDto.Year,
            TrackMetadataBatchFieldDto.TrackNumber,
            TrackMetadataBatchFieldDto.Genre,
            TrackMetadataBatchFieldDto.Cover);
        preview.Tracks.Single(track => track.Title == "Preview Clip").ChangedFields
            .Should().Equal(TrackMetadataBatchFieldDto.Cover);
        preview.ChangedTrackCount.Should().Be(5);
    }

    [Test]
    public async Task UpdateTrackMetadataBatch_WritesOnlyTheChangedFieldsAndNumbersInSelectionOrder()
    {
        byte[] video = Hash("Update/Update Clip.mp4");
        byte[] locked = Hash("Update/Update Locked.mp3");

        HttpResponseMessage response = await _admin.SendJsonAsync("POST", UpdateUrl, Body(
            ["Tres", "Update Clip", "Uno", "Update Locked", "Dos"],
            """{ "album": "Renamed Album", "albumArtists": [{ "name": "Various" }] }""",
            """, "numberInSelectionOrder": true"""));

        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        TrackMetadataBatchResultDto result = (await response.Content.ReadFromJsonAsync<TrackMetadataBatchResultDto>(
            HttpClientExtensions.JsonOptions))!;
        (result.WrittenCount, result.UnchangedCount, result.SkippedCount, result.CoverCount)
            .Should().Be((3, 0, 2, 0));
        result.Tracks.Select(track => track.Outcome).Should().Equal(
            TrackMetadataBatchOutcomeDto.Written,
            TrackMetadataBatchOutcomeDto.NoAudio,
            TrackMetadataBatchOutcomeDto.Written,
            TrackMetadataBatchOutcomeDto.NotWritable,
            TrackMetadataBatchOutcomeDto.Written);
        result.Tracks[0].ChangedFields.Should().Equal(
            TrackMetadataBatchFieldDto.Album,
            TrackMetadataBatchFieldDto.AlbumArtists,
            TrackMetadataBatchFieldDto.TrackNumber);
        result.Tracks.Should().AllSatisfy(track => track.Cover.Should().Be(TrackCoverOutcomeDto.NotSet));

        TrackMetadataDto tres = await MetadataAsync("Tres");
        TrackMetadataDto uno = await MetadataAsync("Uno");
        TrackMetadataDto dos = await MetadataAsync("Dos");
        (tres.Album, tres.TrackNumber, tres.Year, tres.Genre).Should().Be(("Renamed Album", 1, 2001, "Rock"));
        (uno.Album, uno.TrackNumber, uno.Year, uno.Genre).Should().Be(("Renamed Album", 3, 2001, "Rock"));
        (dos.Album, dos.TrackNumber, dos.Year, dos.Genre).Should().Be(("Renamed Album", 5, 2002, "Rock"));
        dos.AlbumArtists.Should().Equal("Various");
        dos.Artists.Select(artist => artist.Name).Should().Equal("Band");
        (await MetadataAsync("Update Locked")).Album.Should().Be("Update Album");
        Hash("Update/Update Clip.mp4").Should().Equal(video);
        Hash("Update/Update Locked.mp3").Should().Equal(locked);
    }

    [Test]
    public async Task UpdateTrackMetadataBatch_TrackWithTheValueAlready_IsNotWritten()
    {
        byte[] same = Hash("Same/Same One.mp3");

        HttpResponseMessage response = await _admin.SendJsonAsync(
            "POST",
            UpdateUrl,
            Body(["Same One", "Same Two"], """{ "genre": "Pop" }"""));

        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        TrackMetadataBatchResultDto result = (await response.Content.ReadFromJsonAsync<TrackMetadataBatchResultDto>(
            HttpClientExtensions.JsonOptions))!;
        result.Tracks.Select(track => track.Outcome).Should().Equal(
            TrackMetadataBatchOutcomeDto.Unchanged,
            TrackMetadataBatchOutcomeDto.Written);
        Hash("Same/Same One.mp3").Should().Equal(same);
        (await BackupCountAsync("Same/Same One.mp3")).Should().Be(0);
        (await BackupCountAsync("Same/Same Two.mp3")).Should().Be(1);
        (await MetadataAsync("Same Two")).Genre.Should().Be("Pop");
    }

    [Test]
    public async Task UpdateTrackMetadataBatch_WithCover_SetsTheOwnCoverOfEveryTrack()
    {
        string picture = await PictureAsync();

        HttpResponseMessage response = await _admin.SendJsonAsync(
            "POST",
            UpdateUrl,
            Body(["Red", "Blue"], null, $$""", "cover": "{{picture}}" """));

        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        TrackMetadataBatchResultDto result = (await response.Content.ReadFromJsonAsync<TrackMetadataBatchResultDto>(
            HttpClientExtensions.JsonOptions))!;
        (result.CoverCount, result.CoverFailedCount, result.UnchangedCount).Should().Be((2, 0, 2));
        result.Tracks.Should().AllSatisfy(track => track.Cover.Should().Be(TrackCoverOutcomeDto.MediaFolder));
        File.Exists(_media.Combine("Cover/Red.jpg")).Should().BeTrue();
        File.Exists(_media.Combine("Cover/Blue.jpg")).Should().BeTrue();
    }

    [Test]
    public async Task UpdateTrackMetadataBatch_UnreadableCover_WritesNothing()
    {
        byte[] kept = Hash("Rejected/Kept.mp3");
        string picture = Convert.ToBase64String("no picture at all"u8.ToArray());

        HttpResponseMessage response = await _admin.SendJsonAsync(
            "POST",
            UpdateUrl,
            Body(["Kept"], """{ "genre": "Changed" }""", $$""", "cover": "{{picture}}" """));

        await response.ShouldBeProblemAsync(HttpStatusCode.UnsupportedMediaType, "cover.unsupported_format");
        Hash("Rejected/Kept.mp3").Should().Equal(kept);
        File.Exists(_media.Combine("Rejected/Kept.jpg")).Should().BeFalse();
    }

    [Test]
    public async Task OpenApi_DescribesTheChangesWithoutTitleAndTrackNumber()
    {
        JsonNode document = (await _anonymous.GetFromJsonAsync<JsonNode>("/openapi/v1.json"))!;

        document["components"]!["schemas"]!["TrackMetadataBatchChanges"]!["properties"]!.AsObject()
            .Select(property => property.Key)
            .Should().BeEquivalentTo("artists", "album", "albumArtists", "year", "discNumber", "genre", "mood");
        document["paths"]!["/api/v1/track-metadata/batch"]!["post"]!["operationId"]!.GetValue<string>()
            .Should().Be("UpdateTrackMetadataBatch");
        document["paths"]!["/api/v1/track-metadata/batch/preview"]!["post"]!["operationId"]!.GetValue<string>()
            .Should().Be("PreviewTrackMetadataBatch");
    }

    private string Body(IReadOnlyList<string> titles, string? changes, string extra = "")
    {
        string ids = string.Join(", ", titles.Select(title => $"\"{Track(title).Id}\""));
        string changesMember = changes is null ? "" : $", \"changes\": {changes}";
        return $$"""{ "trackIds": [{{ids}}]{{changesMember}}{{extra}} }""";
    }

    private async Task<TrackMetadataBatchPreviewDto> PreviewAsync(string body)
    {
        HttpResponseMessage response = await _admin.SendJsonAsync("POST", PreviewUrl, body);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<TrackMetadataBatchPreviewDto>(
            HttpClientExtensions.JsonOptions))!;
    }

    private TrackDto Track(string title)
    {
        return _tracks.Single(track => track.Title == title);
    }

    private Task<TrackMetadataDto> MetadataAsync(string title)
    {
        return _admin.GetJsonAsync<TrackMetadataDto>($"/api/v1/tracks/{Track(title).Id}/metadata");
    }

    private async Task<int> BackupCountAsync(string relativePath)
    {
        await using AsyncServiceScope scope = _factory.Services.CreateAsyncScope();
        WaveMpDbContext db = scope.ServiceProvider.GetRequiredService<WaveMpDbContext>();
        return await db.TagBackups.CountAsync(backup => backup.RelativePath == relativePath);
    }

    private async Task<string> PictureAsync()
    {
        using var folder = new TemporaryDirectory();
        string path = folder.Combine("cover.png");
        await TestMediaGenerator.CreateImageAsync(path, 64, 64);
        return Convert.ToBase64String(await File.ReadAllBytesAsync(path));
    }

    private byte[] Hash(string relativePath)
    {
        using FileStream stream = File.OpenRead(_media.Combine(relativePath));
        return SHA256.HashData(stream);
    }

    private Task AudioAsync(string relativePath, TestTags? tags)
    {
        return TestMediaGenerator.CreateAudioAsync(_media.Combine(relativePath), AudioFormat.Mp3, tags);
    }

    private Task VideoAsync(string relativePath, string title)
    {
        return TestMediaGenerator.CreateVideoAsync(
            _media.Combine(relativePath),
            VideoFormat.Mp4,
            320,
            240,
            new TestTags { Title = title });
    }
}
