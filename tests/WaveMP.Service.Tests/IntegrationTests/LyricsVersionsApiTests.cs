using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using NSubstitute;
using WaveMP.Core.Lyrics.Downloads;
using WaveMP.Service.Dtos;
using WaveMP.Service.Tests.IntegrationTests.Extensions;
using WaveMP.Testing.Files;
using WaveMP.Testing.Media;

namespace WaveMP.Service.Tests.IntegrationTests;

/// <summary>
/// Explicit replacements of lyrics files in a media folder of the test, with a simulated LRCLIB: the old file is kept
/// as a checked copy in the data folder before it is replaced, the earlier files are listed and restored byte for
/// byte, and nothing in the media folder changes when the copy cannot be made.
/// </summary>
[TestFixture]
[Category("Integration")]
public class LyricsVersionsApiTests
{
    /// <summary>
    /// Lyrics a user wrote by hand, in an older encoding (Latin-1) and with Windows line breaks.
    /// </summary>
    private static readonly byte[] _handWritten = Encoding.Latin1.GetBytes(
        "[ti:Hand]\r\n[00:00.10]Von Hand geschrieben\r\n[00:00.40]Grüße an alle\r\n[00:00.70]Dritte Zeile\r\n");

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
        Directory.CreateDirectory(_media.Combine("Band/Album"));
        Directory.CreateDirectory(_media.Combine("Band/Stored"));
        await TestMediaGenerator.CreateAudioAsync(
            _media.Combine("Band/Stored/Stored.mp3"),
            AudioFormat.Mp3,
            new TestTags { Title = "Stored", Artist = "Band", Album = "Stored" });
        foreach (string title in (string[])["Hand", "Guarded", "Damaged"])
        {
            await TestMediaGenerator.CreateAudioAsync(
                _media.Combine($"Band/Album/{title}.mp3"),
                AudioFormat.Mp3,
                new TestTags { Title = title, Artist = "Band", Album = "Album" });
        }

        await File.WriteAllBytesAsync(_media.Combine("Band/Album/Hand.lrc"), _handWritten);
        await File.WriteAllTextAsync(_media.Combine("Band/Album/Guarded.lrc"), "[00:00.10]Guarded own line");
        await File.WriteAllTextAsync(_media.Combine("Band/Album/Damaged.lrc"), "[00:00.10]Damaged own line");

        ILrclibClient lrclib = Substitute.For<ILrclibClient>();
        lrclib.GetAsync(Arg.Any<LrclibQuery>(), Arg.Any<CancellationToken>()).Returns(LrclibResponse.NotFound);
        lrclib.SearchAsync(Arg.Any<LrclibQuery>(), Arg.Any<CancellationToken>()).Returns(LrclibResponse.NotFound);
        lrclib.SearchTextAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(LrclibResponse.NotFound);
        lrclib.GetByIdAsync(Arg.Any<long>(), Arg.Any<CancellationToken>()).Returns(LrclibResponse.NotFound);
        lrclib.GetByIdAsync(77, Arg.Any<CancellationToken>()).Returns(LrclibResponse.Found([new LrclibRecord
        {
            Id = 77,
            TrackName = "Hand",
            ArtistName = "Band",
            Duration = 999,
            PlainLyrics = "Chosen line",
            SyncedLyrics = "[00:00.10]Chosen line",
        }]));

        _factory = new WaveMpWebApplicationFactory(
            "wavemp_tests_service_lyrics_versions",
            freshDatabase: true,
            mediaPath: _media.Path,
            settings: new Dictionary<string, string?>
            {
                ["Lyrics:RequestInterval"] = "00:00:00",
                ["Lyrics:MaxRetryDelay"] = "00:00:00",
            },
            lrclib: lrclib);
        _anonymous = _factory.CreateClient();
        _admin = await _factory.CreateAdminClientAsync();
        UserDto user = await _admin.CreateUserAsync(new { name = $"Listener {HttpClientExtensions.Unique()}" });
        CreatedSessionDto session = await _anonymous.CreateSessionAsync(user.Id);
        _user = _factory.CreateAuthorizedClient(session.Token);

        HttpResponseMessage settings = await _admin.SendJsonAsync(
            "PATCH",
            "/api/v1/settings/library",
            """{ "fileWatcherEnabled": false, "downloadLyrics": true }""");
        settings.StatusCode.Should().Be(HttpStatusCode.OK, await settings.Content.ReadAsStringAsync());
        HttpResponseMessage response = await _admin.PostAsync("/api/v1/scans", null);
        ScanDto queued = (await response.Content.ReadFromJsonAsync<ScanDto>(HttpClientExtensions.JsonOptions))!;
        (await _admin.WaitForScanAsync(queued.Id)).Status.Should().Be(JobRunStatusDto.Succeeded);
        await _admin.WaitForJobsIdleAsync();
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

    private string ReplacedPath => Path.Combine(_factory.DataPath, "lyrics", "replaced");

    [TestCase("GET", "versions")]
    [TestCase("POST", "versions/0193a5a4-0000-7000-8000-000000000000/restorations")]
    public async Task LyricsVersions_WithoutTokenOrAsUser_AreRejected(string method, string path)
    {
        string url = $"/api/v1/tracks/{Track("Hand").Id}/lyrics/{path}";

        (await _anonymous.SendAsync(new HttpRequestMessage(new HttpMethod(method), url))).StatusCode
            .Should().Be(HttpStatusCode.Unauthorized);
        (await _user.SendAsync(new HttpRequestMessage(new HttpMethod(method), url))).StatusCode
            .Should().Be(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task ChoosingLyrics_KeepsTheHandWrittenFileFirst_AndARestoreBringsItBackByteForByte()
    {
        string path = $"/api/v1/tracks/{Track("Hand").Id}/lyrics";
        string lyricsFile = _media.Combine("Band/Album/Hand.lrc");

        HttpResponseMessage chosen = await _admin.SendJsonAsync("PUT", $"{path}/online-match", """{ "matchId": 77 }""");

        chosen.StatusCode.Should().Be(HttpStatusCode.OK, await chosen.Content.ReadAsStringAsync());
        (await File.ReadAllTextAsync(lyricsFile)).Should().Be("Chosen line");
        string copy = Directory.GetFiles(ReplacedPath, "Hand.lrc", SearchOption.AllDirectories)
            .Should().ContainSingle().Subject;
        (await File.ReadAllBytesAsync(copy)).Should().Equal(_handWritten);
        PageDto<LyricsVersionDto> versions = await _admin.GetJsonAsync<PageDto<LyricsVersionDto>>($"{path}/versions");
        LyricsVersionDto handWritten = versions.Items.Should().ContainSingle().Subject;
        handWritten.Should().BeEquivalentTo(new
        {
            FileName = "Hand.lrc",
            Size = (long)_handWritten.Length,
            IsCurrent = false,
            Type = LyricsTypeDto.LineSynchronized,
            LineCount = 3,
            Preview = new[] { "Von Hand geschrieben", "Grüße an alle", "Dritte Zeile" },
        });

        HttpResponseMessage restored = await _admin.PostAsync(
            $"{path}/versions/{handWritten.Id}/restorations",
            null);

        restored.StatusCode.Should().Be(HttpStatusCode.OK, await restored.Content.ReadAsStringAsync());
        LyricsDto lyrics = (await restored.Content.ReadFromJsonAsync<LyricsDto>(HttpClientExtensions.JsonOptions))!;
        lyrics.Source.Should().Be(LyricsSourceDto.File);
        lyrics.FromOtherVersion.Should().BeFalse();
        lyrics.Lines.Select(line => line.Text).Should().Equal("Von Hand geschrieben", "Grüße an alle", "Dritte Zeile");
        (await File.ReadAllBytesAsync(lyricsFile)).Should().Equal(_handWritten);
        Directory.GetFiles(_media.Combine("Band/Album"), "Hand*").Should().HaveCount(2);

        PageDto<LyricsVersionDto> after = await _admin.GetJsonAsync<PageDto<LyricsVersionDto>>($"{path}/versions");
        after.Total.Should().Be(2);
        after.Items.Select(version => (version.Preview.FirstOrDefault(), version.IsCurrent)).Should().Equal(
            ("Chosen line", false),
            ("Von Hand geschrieben", true));
    }

    [Test]
    public async Task UploadingLyrics_DataFolderNotWritable_ChangesNothingInTheMediaFolder()
    {
        string path = $"/api/v1/tracks/{Track("Guarded").Id}/lyrics";
        string lyricsFile = _media.Combine("Band/Album/Guarded.lrc");
        byte[] before = await File.ReadAllBytesAsync(lyricsFile);
        string aside = ReplacedPath + ".aside";
        bool existed = Directory.Exists(ReplacedPath);
        if (existed)
        {
            Directory.Move(ReplacedPath, aside);
        }

        // A file where the folder of the copies has to be: no copy can be made.
        Directory.CreateDirectory(Path.GetDirectoryName(ReplacedPath)!);
        await File.WriteAllTextAsync(ReplacedPath, "in the way");
        try
        {
            HttpResponseMessage response = await _admin.SendJsonAsync(
                "PUT",
                path,
                """{ "text": "[00:00.10]Would replace the own line" }""");

            await response.ShouldBeProblemAsync(HttpStatusCode.ServiceUnavailable, "lyrics.backup_failed");
            await (await _admin.SendJsonAsync("PUT", $"{path}/online-match", """{ "matchId": 77 }"""))
                .ShouldBeProblemAsync(HttpStatusCode.ServiceUnavailable, "lyrics.backup_failed");
            (await File.ReadAllBytesAsync(lyricsFile)).Should().Equal(before);
            Directory.GetFiles(_media.Combine("Band/Album"), "Guarded*").Should().HaveCount(2);
            (await _admin.GetJsonAsync<LyricsDto>(path)).Lines.Select(line => line.Text)
                .Should().Equal("Guarded own line");
        }
        finally
        {
            File.Delete(ReplacedPath);
            if (existed)
            {
                Directory.Move(aside, ReplacedPath);
            }
        }

        (await _admin.GetJsonAsync<PageDto<LyricsVersionDto>>($"{path}/versions")).Items.Should().BeEmpty();
    }

    [Test]
    public async Task RestoreTrackLyricsVersion_DamagedOrUnknownVersion_ChangesNothing()
    {
        string path = $"/api/v1/tracks/{Track("Damaged").Id}/lyrics";
        string lyricsFile = _media.Combine("Band/Album/Damaged.lrc");
        HttpResponseMessage uploaded = await _admin.SendJsonAsync("PUT", path, """{ "text": "Uploaded line" }""");
        uploaded.StatusCode.Should().Be(HttpStatusCode.OK, await uploaded.Content.ReadAsStringAsync());
        LyricsVersionDto kept = (await _admin.GetJsonAsync<PageDto<LyricsVersionDto>>($"{path}/versions"))
            .Items.Single();
        string copy = Directory.GetFiles(ReplacedPath, "Damaged.lrc", SearchOption.AllDirectories).Single();
        byte[] content = await File.ReadAllBytesAsync(copy);
        content[^1] ^= 0x01;
        await File.WriteAllBytesAsync(copy, content);

        await (await _admin.PostAsync($"{path}/versions/{kept.Id}/restorations", null))
            .ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity, "lyrics.version_damaged");
        await (await _admin.PostAsync($"{path}/versions/{Guid.NewGuid()}/restorations", null))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "lyrics.version_not_found");
        string other = $"/api/v1/tracks/{Track("Hand").Id}/lyrics/versions/{kept.Id}/restorations";
        await (await _admin.PostAsync(other, null))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "lyrics.version_not_found");
        await (await _admin.PostAsync($"/api/v1/tracks/{Guid.NewGuid()}/lyrics/versions/{kept.Id}/restorations", null))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "track.not_found");
        await (await _admin.GetAsync($"/api/v1/tracks/{Guid.NewGuid()}/lyrics/versions"))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "track.not_found");

        (await File.ReadAllTextAsync(lyricsFile)).Should().Be("Uploaded line");
    }

    [Test]
    public async Task UploadingLyricsAgain_LyricsInTheDatabase_KeepsThemAndARestoreBringsThemBack()
    {
        string path = $"/api/v1/tracks/{Track("Stored").Id}/lyrics";

        // The folder of the song is gone since the scan, so no lyrics file can be written: lyrics go to the database.
        Directory.Move(_media.Combine("Band/Stored"), _media.Combine("Band/Stored.aside"));
        try
        {
            foreach (string text in (string[])["[00:00.10]Typed by hand\n[00:00.40]Grüße", "Second upload"])
            {
                HttpResponseMessage uploaded = await _admin.SendJsonAsync(
                    "PUT",
                    path,
                    JsonSerializer.Serialize(new { text }));
                uploaded.StatusCode.Should().Be(HttpStatusCode.OK, await uploaded.Content.ReadAsStringAsync());
            }

            PageDto<LyricsVersionDto> versions =
                await _admin.GetJsonAsync<PageDto<LyricsVersionDto>>($"{path}/versions");
            LyricsVersionDto typed = versions.Items.Should().ContainSingle().Subject;
            typed.Should().BeEquivalentTo(new
            {
                FileName = "Stored.lrc",
                Origin = LyricsVersionOriginDto.Database,
                IsCurrent = false,
                Type = LyricsTypeDto.LineSynchronized,
                LineCount = 2,
                Preview = new[] { "Typed by hand", "Grüße" },
            });
            string copy = Directory.GetFiles(ReplacedPath, "Stored.lrc", SearchOption.AllDirectories)
                .Should().ContainSingle().Subject;
            (await File.ReadAllTextAsync(copy)).Should().Be("[00:00.10]Typed by hand\n[00:00.40]Grüße");

            HttpResponseMessage restored = await _admin.PostAsync($"{path}/versions/{typed.Id}/restorations", null);

            restored.StatusCode.Should().Be(HttpStatusCode.OK, await restored.Content.ReadAsStringAsync());
            (await _admin.GetJsonAsync<LyricsDto>(path)).Lines.Select(line => line.Text)
                .Should().Equal("Typed by hand", "Grüße");
            PageDto<LyricsVersionDto> after = await _admin.GetJsonAsync<PageDto<LyricsVersionDto>>($"{path}/versions");
            after.Items.Select(version => (version.Preview.FirstOrDefault(), version.Origin, version.IsCurrent))
                .Should().Equal(
                    ("Second upload", LyricsVersionOriginDto.Database, false),
                    ("Typed by hand", LyricsVersionOriginDto.Database, true));
        }
        finally
        {
            Directory.Move(_media.Combine("Band/Stored.aside"), _media.Combine("Band/Stored"));
        }

        Directory.GetFiles(_media.Combine("Band/Stored")).Should().ContainSingle();
    }

    private TrackDto Track(string title)
    {
        return _tracks.Single(track => track.Title == title);
    }
}
