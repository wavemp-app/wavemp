using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using AwesomeAssertions;
using WaveMP.Service.Dtos;
using WaveMP.Service.Tests.IntegrationTests.Extensions;
using WaveMP.Service.Tests.IntegrationTests.Waits;
using WaveMP.Testing.Files;
using WaveMP.Testing.Media;

namespace WaveMP.Service.Tests.IntegrationTests;

/// <summary>
/// The upload of audio and video files into the import pipeline with synthetic media made by ffmpeg: whole files
/// and files in parts land in the media folder after the layout template, join the library and wait in the review;
/// broken and protected files are rejected with a code. The file watcher is off; the pipeline runs in the background.
/// </summary>
[TestFixture]
[Category("Integration")]
public class ImportsApiTests
{
    private const string ImportsPath = "/api/v1/imports";

    private TemporaryDirectory _media = null!;
    private TemporaryDirectory _files = null!;
    private WaveMpWebApplicationFactory _factory = null!;
    private HttpClient _anonymous = null!;
    private HttpClient _admin = null!;
    private HttpClient _listener = null!;
    private HttpClient _importer = null!;
    private UserDto _importerUser = null!;
    private string _importerToken = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        _media = new TemporaryDirectory();
        _files = new TemporaryDirectory();
        _factory = new WaveMpWebApplicationFactory(
            "wavemp_tests_service_imports",
            freshDatabase: true,
            mediaPath: _media.Path,
            settings: new Dictionary<string, string?> { ["Imports:StartupDelay"] = "00:00:00" });
        _anonymous = _factory.CreateClient();
        _admin = await _factory.CreateAdminClientAsync();
        UserDto listener = await _admin.CreateUserAsync(new { name = $"Listener {HttpClientExtensions.Unique()}" });
        _listener = _factory.CreateAuthorizedClient((await _anonymous.CreateSessionAsync(listener.Id)).Token);
        _importerUser = await _admin.CreateUserAsync(new
        {
            name = $"Importer {HttpClientExtensions.Unique()}",
            canImportFiles = true,
        });
        _importerToken = (await _anonymous.CreateSessionAsync(_importerUser.Id)).Token;
        _importer = _factory.CreateAuthorizedClient(_importerToken);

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
        _listener?.Dispose();
        _admin?.Dispose();
        _anonymous?.Dispose();
        await _factory.DeleteDatabaseAsync();
        await _factory.DisposeAsync();
        _files.Dispose();
        _media.Dispose();
    }

    private static IEnumerable<TestCaseData> Endpoints()
    {
        string id = Guid.NewGuid().ToString();
        yield return new TestCaseData("GET", ImportsPath).SetArgDisplayNames("ListImports");
        yield return new TestCaseData("GET", $"{ImportsPath}/{id}").SetArgDisplayNames("GetImport");
        yield return new TestCaseData("POST", $"{ImportsPath}/uploads").SetArgDisplayNames("CreateImportUpload");
        yield return new TestCaseData("PATCH", $"{ImportsPath}/{id}/content?offset=0")
            .SetArgDisplayNames("AppendImportUpload");
        yield return new TestCaseData("DELETE", $"{ImportsPath}/{id}").SetArgDisplayNames("DeleteImport");
    }

    [TestCaseSource(nameof(Endpoints))]
    public async Task Endpoints_WithoutSession_ReturnUnauthorized(string method, string path)
    {
        await (await _anonymous.SendJsonAsync(method, path, method is "POST" or "PATCH" ? "{}" : null))
            .ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "auth.unauthorized");
    }

    [TestCaseSource(nameof(Endpoints))]
    public async Task Endpoints_ProfileWithoutThePermission_ReturnForbidden(string method, string path)
    {
        await (await _listener.SendJsonAsync(method, path, method is "POST" or "PATCH" ? "{}" : null))
            .ShouldBeProblemAsync(HttpStatusCode.Forbidden, "auth.forbidden");
    }

    [Test]
    public async Task UploadImportFiles_ProfileWithoutThePermission_ReturnsForbidden()
    {
        using MultipartFormDataContent content = Form(("Song.mp3", [1, 2, 3]));

        HttpResponseMessage response = await _listener.PostAsync(ImportsPath, content);

        await response.ShouldBeProblemAsync(HttpStatusCode.Forbidden, "auth.forbidden");
    }

    [Test]
    public async Task UpdateUser_GrantsThePermission_TheProfileMayImportWithItsSession()
    {
        UserDto user = await _admin.CreateUserAsync(new { name = $"Later {HttpClientExtensions.Unique()}" });
        user.CanImportFiles.Should().BeFalse();
        using HttpClient client = _factory.CreateAuthorizedClient((await _anonymous.CreateSessionAsync(user.Id)).Token);
        (await client.GetAsync(ImportsPath)).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        HttpResponseMessage updated = await _admin.SendJsonAsync(
            "PATCH",
            $"/api/v1/users/{user.Id}",
            """{ "canImportFiles": true }""");

        updated.StatusCode.Should().Be(HttpStatusCode.OK, await updated.Content.ReadAsStringAsync());
        (await updated.Content.ReadFromJsonAsync<UserDto>(HttpClientExtensions.JsonOptions))!
            .CanImportFiles.Should().BeTrue();
        (await client.GetAsync(ImportsPath)).StatusCode.Should().Be(HttpStatusCode.OK);
        SessionDto session = await client.GetJsonAsync<SessionDto>("/api/v1/sessions/current");
        session.Permissions.Should().Equal(PermissionDto.ImportFiles);
    }

    [Test]
    public async Task UploadImportFiles_TaggedSongs_LandInTheLibraryAndWaitInTheReview()
    {
        byte[] first = await AudioAsync("first.mp3", new TestTags
        {
            Title = "Multipart One",
            Artist = "Upload Band",
            AlbumArtist = "Upload Band",
            Album = "Uploads",
            Track = "1",
        });
        byte[] second = await AudioAsync("second.mp3", new TestTags
        {
            Title = "Multipart Two",
            Artist = "Upload Band",
            AlbumArtist = "Upload Band",
            Album = "Uploads",
            Track = "2",
        });
        using MultipartFormDataContent content = Form(("a.mp3", first), ("b.mp3", second));

        HttpResponseMessage response = await _importer.PostAsync(ImportsPath, content);

        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        ImportBatchDto batch = (await response.Content.ReadFromJsonAsync<ImportBatchDto>(
            HttpClientExtensions.JsonOptions))!;
        batch.Items.Select(item => (item.FileName, item.Kind, item.SizeBytes, item.UserId)).Should().Equal(
            ("a.mp3", MediaFileKindDto.Audio, first.LongLength, _importerUser.Id),
            ("b.mp3", MediaFileKindDto.Audio, second.LongLength, _importerUser.Id));
        List<ImportDto> done = [];
        foreach (ImportDto item in batch.Items)
        {
            done.Add(await WaitForEndAsync(_importer, item.Id));
        }

        done.Select(item => item.Status).Should().AllBeEquivalentTo(ImportStatusDto.Imported);
        done.Select(item => item.TargetPath).Should().Equal(
            "Upload Band/Uploads/01 Multipart One.mp3",
            "Upload Band/Uploads/02 Multipart Two.mp3");
        done.Select(item => item.Lookup!.Status).Should().AllBeEquivalentTo(ImportLookupStatusDto.Skipped);
        File.Exists(_media.Combine("Upload Band/Uploads/01 Multipart One.mp3")).Should().BeTrue();
        PageDto<TrackReviewDto> reviews = await _admin.GetJsonAsync<PageDto<TrackReviewDto>>(
            "/api/v1/track-reviews?status=unreviewed&limit=100");
        reviews.Items.Select(review => review.TrackId).Should().Contain(done.Select(item => item.TrackId!.Value));
    }

    [Test]
    public async Task AppendImportUpload_FileInParts_IsImportedAndToldLive()
    {
        byte[] video = await VideoAsync("clip.mkv", new TestTags
        {
            Title = "Chunked Clip",
            Artist = "Chunk Band",
            AlbumArtist = "Chunk Band",
            Album = "Parts",
            Track = "4",
        });
        await using DeviceHubClient hub = await ConnectAsync();
        HttpResponseMessage created = await _importer.PostAsJsonAsync(
            $"{ImportsPath}/uploads",
            new { fileName = "Chunked Clip.MKV", sizeBytes = video.LongLength });
        created.StatusCode.Should().Be(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        ImportDto upload = (await created.Content.ReadFromJsonAsync<ImportDto>(HttpClientExtensions.JsonOptions))!;
        created.Headers.Location!.ToString().Should().EndWith($"{ImportsPath}/{upload.Id}");
        upload.Status.Should().Be(ImportStatusDto.Uploading);
        upload.Kind.Should().Be(MediaFileKindDto.Video);
        int half = video.Length / 2;

        ImportDto afterFirst = await AppendAsync(_importer, upload.Id, 0, video[..half]);
        HttpResponseMessage gap = await AppendRawAsync(_importer, upload.Id, half + 10, video[half..]);
        ImportDto afterSecond = await AppendAsync(_importer, upload.Id, half, video[half..]);

        afterFirst.ReceivedBytes.Should().Be(half);
        afterFirst.Status.Should().Be(ImportStatusDto.Uploading);
        await gap.ShouldBeProblemAsync(HttpStatusCode.Conflict, "import.offset_mismatch");
        afterSecond.ReceivedBytes.Should().Be(video.LongLength);
        ImportDto imported = await hub.NextMatchingAsync<ImportDto>(
            DeviceHubClient.ImportChanged,
            changed => changed.Id == upload.Id && changed.Status != ImportStatusDto.Uploading
                && changed.Status != ImportStatusDto.Queued && changed.Status != ImportStatusDto.Processing);
        imported.Status.Should().Be(ImportStatusDto.Imported, imported.ErrorCode?.ToString());
        imported.TargetPath.Should().Be("Chunk Band/Parts/04 Chunked Clip.mkv");
        await (await AppendRawAsync(_importer, upload.Id, video.Length, [1]))
            .ShouldBeProblemAsync(HttpStatusCode.Conflict, "import.not_uploading");
    }

    [Test]
    public async Task UploadImportFiles_BrokenProtectedAndUnsupportedFiles_AreRejectedWithTheirCodes()
    {
        string broken = _files.Combine("broken.mp3");
        TestMediaGenerator.CreateCorruptFile(broken);
        // ffprobe reports a FLAC stream for these bytes, of which nothing can be decoded.
        string brokenFlac = _files.Combine("broken.flac");
        TestMediaGenerator.CreateCorruptFile(brokenFlac);
        string protectedFile = _files.Combine("protected.m4a");
        await TestMediaGenerator.CreateProtectedAudioAsync(protectedFile, new TestTags { Title = "Bought" });
        using MultipartFormDataContent content = Form(
            ("broken.mp3", await File.ReadAllBytesAsync(broken)),
            ("protected.m4a", await File.ReadAllBytesAsync(protectedFile)),
            ("notes.txt", "text"u8.ToArray()),
            ("broken.flac", await File.ReadAllBytesAsync(brokenFlac)));

        HttpResponseMessage response = await _importer.PostAsync(ImportsPath, content);

        ImportBatchDto batch = (await response.Content.ReadFromJsonAsync<ImportBatchDto>(
            HttpClientExtensions.JsonOptions))!;
        batch.Items[2].Status.Should().Be(ImportStatusDto.Rejected);
        batch.Items[2].ErrorCode.Should().Be(ImportErrorCodeDto.UnsupportedFormat);
        ImportDto unreadable = await WaitForEndAsync(_importer, batch.Items[0].Id);
        ImportDto drm = await WaitForEndAsync(_importer, batch.Items[1].Id);
        ImportDto undecodable = await WaitForEndAsync(_importer, batch.Items[3].Id);
        (unreadable.Status, unreadable.ErrorCode)
            .Should().Be((ImportStatusDto.Rejected, ImportErrorCodeDto.Unreadable));
        (drm.Status, drm.ErrorCode).Should().Be((ImportStatusDto.Rejected, ImportErrorCodeDto.Protected));
        (undecodable.Status, undecodable.ErrorCode)
            .Should().Be((ImportStatusDto.Rejected, ImportErrorCodeDto.Unreadable));
        Directory.EnumerateFiles(_media.Path, "*.m4a", SearchOption.AllDirectories).Should().BeEmpty();
        undecodable.TargetPath.Should().BeNull("the file is rejected before it gets a place in the library");
        string json = await (await _importer.GetAsync($"{ImportsPath}/{drm.Id}")).Content.ReadAsStringAsync();
        json.Should().Contain("\"errorCode\":\"protected\"");
    }

    [Test]
    public async Task UploadImportFiles_NoFiles_ReturnsValidationProblem()
    {
        using MultipartFormDataContent content = new();
        content.Add(new StringContent("x"), "other");

        HttpResponseMessage response = await _importer.PostAsync(ImportsPath, content);

        IReadOnlyList<ValidationErrorDto> errors = await response.ShouldBeValidationProblemAsync();
        errors.Should().ContainSingle(error => error.Field == "files" && error.Code == ValidationErrorCodeDto.Required);
    }

    [Test]
    public async Task CreateImportUpload_FileThatIsNoAudioOrVideo_ReturnsUnsupportedMediaType()
    {
        HttpResponseMessage response = await _importer.PostAsJsonAsync(
            $"{ImportsPath}/uploads",
            new { fileName = "cover.jpg", sizeBytes = 100 });

        await response.ShouldBeProblemAsync(HttpStatusCode.UnsupportedMediaType, "import.unsupported_format");
    }

    [Test]
    public async Task CreateImportUpload_FileLargerThanTheLimit_ReturnsTooLarge()
    {
        HttpResponseMessage response = await _importer.PostAsJsonAsync(
            $"{ImportsPath}/uploads",
            new { fileName = "movie.mkv", sizeBytes = 1L << 40 });

        await response.ShouldBeProblemAsync(HttpStatusCode.RequestEntityTooLarge, "import.too_large");
    }

    [Test]
    public async Task CreateImportUpload_InvalidRequest_ReturnsValidationProblem()
    {
        HttpResponseMessage response = await _importer.PostAsJsonAsync(
            $"{ImportsPath}/uploads",
            new { fileName = "", sizeBytes = 0 });

        IReadOnlyList<ValidationErrorDto> errors = await response.ShouldBeValidationProblemAsync();
        errors.Select(error => error.Field).Should().Contain(["fileName", "sizeBytes"]);
    }

    [Test]
    public async Task AppendImportUpload_PartLargerThanTheFile_ReturnsTooLarge()
    {
        ImportDto upload = await StartAsync(_importer, "Short.flac", 2);

        HttpResponseMessage response = await AppendRawAsync(_importer, upload.Id, 0, [1, 2, 3]);

        await response.ShouldBeProblemAsync(HttpStatusCode.RequestEntityTooLarge, "import.too_large");
    }

    [Test]
    public async Task AppendImportUpload_UnknownImportOrOffsetMissing_ReturnsNotFoundOrValidationProblem()
    {
        HttpResponseMessage unknown = await AppendRawAsync(_importer, Guid.NewGuid(), 0, [1]);
        HttpResponseMessage noOffset = await _importer.PatchAsync(
            $"{ImportsPath}/{Guid.NewGuid()}/content",
            new ByteArrayContent([1]));

        await unknown.ShouldBeProblemAsync(HttpStatusCode.NotFound, "import.not_found");
        (await noOffset.ShouldBeValidationProblemAsync()).Should().ContainSingle(error => error.Field == "offset");
    }

    [Test]
    public async Task ListImports_AdminAndProfile_SeeAllOrTheirOwnImports()
    {
        ImportDto own = await StartAsync(_importer, "Own.flac", 10);
        ImportDto admins = await StartAsync(_admin, "Admins.flac", 10);

        PageDto<ImportDto> importer = await _importer.GetJsonAsync<PageDto<ImportDto>>(
            $"{ImportsPath}?status=uploading&limit=100");
        PageDto<ImportDto> admin = await _admin.GetJsonAsync<PageDto<ImportDto>>(
            $"{ImportsPath}?status=uploading&limit=100");
        PageDto<ImportDto> adminOwn = await _admin.GetJsonAsync<PageDto<ImportDto>>(
            $"{ImportsPath}?status=uploading&mine=true&limit=100");
        HttpResponseMessage foreign = await _importer.GetAsync($"{ImportsPath}/{admins.Id}");

        importer.Items.Select(item => item.Id).Should().Contain(own.Id).And.NotContain(admins.Id);
        admin.Items.Select(item => item.Id).Should().Contain([own.Id, admins.Id]);
        adminOwn.Items.Select(item => item.Id).Should().Contain(admins.Id).And.NotContain(own.Id);
        await foreign.ShouldBeProblemAsync(HttpStatusCode.NotFound, "import.not_found");
        await (await _importer.GetAsync($"{ImportsPath}?status=unknown"))
            .ShouldBeValidationProblemAsync();
    }

    [Test]
    public async Task DeleteImport_UnfinishedUpload_CancelsIt()
    {
        ImportDto upload = await StartAsync(_importer, "Cancel.flac", 10);
        await AppendAsync(_importer, upload.Id, 0, [1, 2, 3]);

        HttpResponseMessage deleted = await _importer.DeleteAsync($"{ImportsPath}/{upload.Id}");

        deleted.StatusCode.Should().Be(HttpStatusCode.NoContent);
        await (await _importer.GetAsync($"{ImportsPath}/{upload.Id}"))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "import.not_found");
        await (await _importer.DeleteAsync($"{ImportsPath}/{upload.Id}"))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "import.not_found");
    }

    private async Task<DeviceHubClient> ConnectAsync()
    {
        var hub = DeviceHubClient.Create(_factory.Server, async () =>
        {
            HttpResponseMessage response = await _importer.PostAsync("/api/v1/me/device-hub-tickets", null);
            return (await response.Content.ReadFromJsonAsync<DeviceHubTicketDto>(
                HttpClientExtensions.JsonOptions))!.Ticket;
        });
        await hub.StartAsync();
        return hub;
    }

    private static async Task<ImportDto> StartAsync(HttpClient client, string fileName, long size)
    {
        HttpResponseMessage response = await client.PostAsJsonAsync(
            $"{ImportsPath}/uploads",
            new { fileName, sizeBytes = size });
        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<ImportDto>(HttpClientExtensions.JsonOptions))!;
    }

    private static async Task<ImportDto> AppendAsync(HttpClient client, Guid id, long offset, byte[] part)
    {
        HttpResponseMessage response = await AppendRawAsync(client, id, offset, part);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<ImportDto>(HttpClientExtensions.JsonOptions))!;
    }

    private static Task<HttpResponseMessage> AppendRawAsync(HttpClient client, Guid id, long offset, byte[] part)
    {
        ByteArrayContent content = new(part);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        return client.PatchAsync($"{ImportsPath}/{id}/content?offset={offset}", content);
    }

    private static Task<ImportDto> WaitForEndAsync(HttpClient client, Guid id)
    {
        return BackgroundWait.UntilAsync(
            () => client.GetJsonAsync<ImportDto>($"{ImportsPath}/{id}"),
            item => item.Status is ImportStatusDto.Imported or ImportStatusDto.Rejected or ImportStatusDto.Failed,
            item => $"the import {id} is still {item.Status} at {item.Stage}");
    }

    private static MultipartFormDataContent Form(params (string FileName, byte[] Content)[] files)
    {
        MultipartFormDataContent form = [];
        foreach ((string fileName, byte[] bytes) in files)
        {
            ByteArrayContent part = new(bytes);
            part.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            form.Add(part, "files", fileName);
        }

        return form;
    }

    private async Task<byte[]> AudioAsync(string name, TestTags tags)
    {
        string path = _files.Combine(name);
        await TestMediaGenerator.CreateAudioAsync(path, AudioFormat.Mp3, tags);
        return await File.ReadAllBytesAsync(path);
    }

    private async Task<byte[]> VideoAsync(string name, TestTags tags)
    {
        string path = _files.Combine(name);
        await TestMediaGenerator.CreateVideoAsync(path, VideoFormat.Mkv, 64, 48, tags);
        return await File.ReadAllBytesAsync(path);
    }
}
