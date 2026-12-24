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
/// The ripped audio CDs of the desktop apps with a synthetic table of contents and WAV files made by ffmpeg: the
/// rip takes one WAV file per track, its worker encodes them to FLAC and hands them to the import pipeline. The
/// substitute of MusicBrainz is unavailable, so the CD-Text names the songs.
/// </summary>
[TestFixture]
[Category("Integration")]
public class CdRipsApiTests
{
    private const string RipsPath = "/api/v1/cd-rips";

    // Two tracks of 2 and 1 seconds.
    private const string Toc = """{ "firstTrack": 1, "leadOutOffset": 375, "trackOffsets": [150, 300] }""";

    private TemporaryDirectory _media = null!;
    private TemporaryDirectory _files = null!;
    private WaveMpWebApplicationFactory _factory = null!;
    private HttpClient _anonymous = null!;
    private HttpClient _admin = null!;
    private HttpClient _listener = null!;
    private HttpClient _importer = null!;
    private HttpClient _otherImporter = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        _media = new TemporaryDirectory();
        _files = new TemporaryDirectory();
        _factory = new WaveMpWebApplicationFactory(
            "wavemp_tests_service_cdrips",
            freshDatabase: true,
            mediaPath: _media.Path,
            settings: new Dictionary<string, string?>
            {
                ["Imports:StartupDelay"] = "00:00:00",
                ["CdRips:StartupDelay"] = "00:00:00",
                ["CdRips:ImportCheckInterval"] = "00:00:00.2",
                ["CdRips:TrackLengthTolerance"] = "00:00:00.5",
            });
        _anonymous = _factory.CreateClient();
        _admin = await _factory.CreateAdminClientAsync();
        UserDto listener = await _admin.CreateUserAsync(new { name = $"Listener {HttpClientExtensions.Unique()}" });
        _listener = _factory.CreateAuthorizedClient((await _anonymous.CreateSessionAsync(listener.Id)).Token);
        _importer = await ImporterAsync();
        _otherImporter = await ImporterAsync();

        HttpResponseMessage settings = await _admin.SendJsonAsync(
            "PATCH",
            "/api/v1/settings/library",
            """{ "fileWatcherEnabled": false }""");
        settings.StatusCode.Should().Be(HttpStatusCode.OK, await settings.Content.ReadAsStringAsync());
    }

    [OneTimeTearDown]
    public async Task OneTimeTearDown()
    {
        _otherImporter?.Dispose();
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
        yield return new TestCaseData("GET", RipsPath).SetArgDisplayNames("ListCdRips");
        yield return new TestCaseData("POST", RipsPath).SetArgDisplayNames("CreateCdRip");
        yield return new TestCaseData("GET", $"{RipsPath}/{id}").SetArgDisplayNames("GetCdRip");
        yield return new TestCaseData("PUT", $"{RipsPath}/{id}/tracks/1/audio").SetArgDisplayNames("UploadCdRipTrack");
        yield return new TestCaseData("DELETE", $"{RipsPath}/{id}").SetArgDisplayNames("DeleteCdRip");
    }

    [TestCaseSource(nameof(Endpoints))]
    public async Task Endpoints_WithoutSession_ReturnUnauthorized(string method, string path)
    {
        await (await _anonymous.SendJsonAsync(method, path, method is "POST" or "PUT" ? "{}" : null))
            .ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "auth.unauthorized");
    }

    [TestCaseSource(nameof(Endpoints))]
    public async Task Endpoints_ProfileWithoutThePermission_ReturnForbidden(string method, string path)
    {
        await (await _listener.SendJsonAsync(method, path, method is "POST" or "PUT" ? "{}" : null))
            .ShouldBeProblemAsync(HttpStatusCode.Forbidden, "auth.forbidden");
    }

    private static IEnumerable<TestCaseData> InvalidDiscs()
    {
        yield return new TestCaseData(
                """{ "leadOutOffset": 375, "trackOffsets": [150] }""",
                Error("firstTrack", ValidationErrorCodeDto.Required))
            .SetArgDisplayNames("NoFirstTrack");
        yield return new TestCaseData(
                """{ "firstTrack": 1, "leadOutOffset": 375, "trackOffsets": [] }""",
                Error("trackOffsets", ValidationErrorCodeDto.MinItems, min: 1))
            .SetArgDisplayNames("NoTracks");
        yield return new TestCaseData(
                """{ "firstTrack": 98, "leadOutOffset": 900, "trackOffsets": [150, 300, 450] }""",
                Error("trackOffsets", ValidationErrorCodeDto.MaxItems, max: 2))
            .SetArgDisplayNames("TracksBeyond99");
        yield return new TestCaseData(
                """{ "firstTrack": 1, "leadOutOffset": 375, "trackOffsets": [300, 150] }""",
                Error("trackOffsets", ValidationErrorCodeDto.InvalidValue))
            .SetArgDisplayNames("OffsetsNotAscending");
        yield return new TestCaseData(
                """{ "firstTrack": 1, "leadOutOffset": 300, "trackOffsets": [150, 300] }""",
                Error("leadOutOffset", ValidationErrorCodeDto.InvalidValue))
            .SetArgDisplayNames("LeadOutInsideTheLastTrack");
        yield return new TestCaseData(
                """
                { "firstTrack": 1, "leadOutOffset": 375, "trackOffsets": [150, 300],
                  "cdText": { "tracks": [{ "number": 3, "title": "Bonus" }] } }
                """,
                Error("cdText.tracks", ValidationErrorCodeDto.InvalidValue))
            .SetArgDisplayNames("CdTextOfAnUnknownTrack");
    }

    [TestCaseSource(nameof(InvalidDiscs))]
    public async Task CreateCdRip_InvalidDisc_ReportsTheCodeOfTheField(string body, ValidationErrorDto expected)
    {
        HttpResponseMessage response = await _importer.SendJsonAsync("POST", RipsPath, body);

        (await response.ShouldBeValidationProblemAsync()).Should().ContainEquivalentOf(expected);
    }

    [Test]
    public async Task Rip_TwoTracksWithCdText_EndInTheLibraryAsFlacFiles()
    {
        HttpResponseMessage created = await _importer.SendJsonAsync(
            "POST",
            RipsPath,
            """
            { "firstTrack": 1, "leadOutOffset": 375, "trackOffsets": [150, 300],
              "cdText": { "albumTitle": "Ripped Album", "albumPerformer": "Ripped Band",
                          "tracks": [{ "number": 1, "title": "Ripped One" }, { "number": 2, "title": "Ripped Two" }] } }
            """);
        created.StatusCode.Should().Be(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        CdRipDto rip = (await created.Content.ReadFromJsonAsync<CdRipDto>(HttpClientExtensions.JsonOptions))!;
        created.Headers.Location!.AbsolutePath.Should().Be($"{RipsPath}/{rip.Id}");
        rip.Status.Should().Be(CdRipStatusDto.Uploading);
        rip.DiscId.Should().HaveLength(28);
        rip.Tracks.Select(track => (track.Number, track.Sectors, track.DurationMs, track.Uploaded))
            .Should().Equal((1, 150, 2000, false), (2, 75, 1000, false));

        (await UploadAsync(_importer, rip.Id, 1, await WaveAsync("one.wav", 2))).Status
            .Should().Be(CdRipStatusDto.Uploading);
        await (await PutAsync(_otherImporter, rip.Id, 2, await WaveAsync("two.wav", 1)))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "cdrip.not_found");
        (await UploadAsync(_importer, rip.Id, 2, await WaveAsync("two.wav", 1))).Status
            .Should().Be(CdRipStatusDto.Queued);

        CdRipDto done = await BackgroundWait.UntilAsync(
            () => _importer.GetJsonAsync<CdRipDto>($"{RipsPath}/{rip.Id}"),
            entry => entry.Status is CdRipStatusDto.Completed or CdRipStatusDto.Failed,
            entry => $"the rip is {entry.Status}");

        done.Status.Should().Be(CdRipStatusDto.Completed);
        done.Lookup!.Status.Should().Be(CdRipLookupStatusDto.Failed);
        done.Lookup.Source.Should().Be(CdRipMetadataSourceDto.CdText);
        done.AlbumTitle.Should().Be("Ripped Album");
        done.AlbumArtist.Should().Be("Ripped Band");
        done.AlbumId.Should().NotBeNull();
        done.CoverStatus.Should().Be(CdRipCoverStatusDto.Skipped);
        done.Tracks.Should().OnlyContain(track => track.ImportId != null);
        foreach (CdRipTrackDto track in done.Tracks)
        {
            ImportDto import = await _importer.GetJsonAsync<ImportDto>($"/api/v1/imports/{track.ImportId}");
            import.Origin.Should().Be(ImportOriginDto.Cd);
            import.Status.Should().Be(ImportStatusDto.Imported);
        }

        string[] files = Directory.GetFiles(_media.Path, "*.flac", SearchOption.AllDirectories);
        files.Select(Path.GetFileName).Should().BeEquivalentTo("01 Ripped One.flac", "02 Ripped Two.flac");
        PageDto<CdRipDto> mine = await _importer.GetJsonAsync<PageDto<CdRipDto>>($"{RipsPath}?mine=true");
        mine.Items.Select(entry => entry.Id).Should().Contain(rip.Id);
        (await _otherImporter.GetJsonAsync<PageDto<CdRipDto>>(RipsPath)).Items.Should().BeEmpty();
        (await _admin.GetJsonAsync<PageDto<CdRipDto>>(RipsPath)).Items.Select(entry => entry.Id)
            .Should().Contain(rip.Id);

        await (await PutAsync(_importer, rip.Id, 1, await WaveAsync("one.wav", 2)))
            .ShouldBeProblemAsync(HttpStatusCode.Conflict, "cdrip.not_uploading");
        (await _importer.DeleteAsync($"{RipsPath}/{rip.Id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        await (await _importer.GetAsync($"{RipsPath}/{rip.Id}"))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "cdrip.not_found");
    }

    [Test]
    public async Task UploadCdRipTrack_FileThatDoesNotFit_ReportsTheCode()
    {
        HttpResponseMessage created = await _importer.SendJsonAsync("POST", RipsPath, Toc);
        CdRipDto rip = (await created.Content.ReadFromJsonAsync<CdRipDto>(HttpClientExtensions.JsonOptions))!;
        string text = Path.Combine(_files.Path, "notes.wav");
        await File.WriteAllTextAsync(text, "no audio");

        await (await PutAsync(_importer, rip.Id, 3, await WaveAsync("one.wav", 2)))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "cdrip.track_not_found");
        await (await PutAsync(_importer, rip.Id, 1, text))
            .ShouldBeProblemAsync(HttpStatusCode.UnsupportedMediaType, "cdrip.not_wave");
        await (await PutAsync(_importer, rip.Id, 1, await WaveAsync("mono.wav", 2, "-ac", "1")))
            .ShouldBeProblemAsync(HttpStatusCode.UnsupportedMediaType, "cdrip.not_cd_audio");
        await (await PutAsync(_importer, rip.Id, 1, await WaveAsync("short.wav", 0.5)))
            .ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity, "cdrip.length_mismatch");
        await (await PutAsync(_importer, Guid.NewGuid(), 1, await WaveAsync("one.wav", 2)))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "cdrip.not_found");

        CdRipDto current = await _importer.GetJsonAsync<CdRipDto>($"{RipsPath}/{rip.Id}");
        current.Status.Should().Be(CdRipStatusDto.Uploading);
        current.Tracks.Should().OnlyContain(track => !track.Uploaded);
        (await _importer.DeleteAsync($"{RipsPath}/{rip.Id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    private async Task<HttpClient> ImporterAsync()
    {
        UserDto user = await _admin.CreateUserAsync(new
        {
            name = $"Ripper {HttpClientExtensions.Unique()}",
            canImportFiles = true,
        });
        return _factory.CreateAuthorizedClient((await _anonymous.CreateSessionAsync(user.Id)).Token);
    }

    private async Task<string> WaveAsync(string name, double seconds, params string[] options)
    {
        string path = Path.Combine(_files.Path, Guid.NewGuid().ToString("N") + "-" + name);
        string duration = seconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
        await FfmpegTool.RunAsync(
        [
            "-f", "lavfi", "-i", $"sine=frequency=440:sample_rate=44100:duration={duration}",
            .. options.Length > 0 ? options : ["-ac", "2"],
            "-c:a", "pcm_s16le", path,
        ]);
        return path;
    }

    private static async Task<HttpResponseMessage> PutAsync(HttpClient client, Guid id, int number, string path)
    {
        using ByteArrayContent content = new(await File.ReadAllBytesAsync(path));
        content.Headers.ContentType = new MediaTypeHeaderValue("audio/wav");
        return await client.PutAsync($"{RipsPath}/{id}/tracks/{number}/audio", content);
    }

    private static async Task<CdRipDto> UploadAsync(HttpClient client, Guid id, int number, string path)
    {
        HttpResponseMessage response = await PutAsync(client, id, number, path);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<CdRipDto>(HttpClientExtensions.JsonOptions))!;
    }

    private static ValidationErrorDto Error(string field, ValidationErrorCodeDto code, int? min = null, int? max = null)
    {
        return new ValidationErrorDto { Field = field, Code = code, Min = min, Max = max };
    }
}
