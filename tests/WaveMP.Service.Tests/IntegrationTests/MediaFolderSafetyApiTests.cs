using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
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
/// Automatic processes never overwrite a file in the media folder: the scan and every background job run twice on a
/// library full of pictures and lyrics files, with lyrics downloads switched on and a simulated LRCLIB that has lyrics
/// for every song (the moves of pictures on start are covered by the tests of WaveMP.Core.Images). Every file that
/// was there before keeps its content; new files may only appear next to them.
/// </summary>
[TestFixture]
[Category("Integration")]
public class MediaFolderSafetyApiTests
{
    private TemporaryDirectory _media = null!;
    private WaveMpWebApplicationFactory _factory = null!;
    private HttpClient _admin = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        _media = new TemporaryDirectory();
        await AudioAsync("Band/Album/01 One.mp3", "Band", "Album", "One");
        await AudioAsync("Band/Album/02 Two.mp3", "Band", "Album", "Two");
        await TestMediaGenerator.CreateImageAsync(_media.Combine("Band/Album/cover.jpg"), 60, 60);
        await TestMediaGenerator.CreateImageAsync(_media.Combine("Band/Album/Folder.PNG"), 61, 61);
        await TestMediaGenerator.CreateImageAsync(_media.Combine("Band/Album/01 One.jpg"), 62, 62);
        await TestMediaGenerator.CreateImageAsync(_media.Combine("Band/artist.jpg"), 63, 63);
        File.WriteAllText(_media.Combine("Band/Album/02 Two.lrc"), "[00:00.10]Own lyrics of the user");
        await AudioAsync("Shared/Best Of.mp3", "Band X", "Best Of", "Best Of");
        await AudioAsync("Shared/02 Hit.mp3", "Band Y", "Greatest Hits", "Hit");
        await TestMediaGenerator.CreateImageAsync(_media.Combine("Shared/Best Of.album.jpg"), 64, 64);
        await AudioAsync("Loose/Single.mp3", "Solo", "Single", "Single");

        ILrclibClient lrclib = Substitute.For<ILrclibClient>();
        lrclib.GetAsync(Arg.Any<LrclibQuery>(), Arg.Any<CancellationToken>())
            .Returns(call => LrclibResponse.Found([RecordOf(call.Arg<LrclibQuery>())]));
        lrclib.SearchAsync(Arg.Any<LrclibQuery>(), Arg.Any<CancellationToken>())
            .Returns(call => LrclibResponse.Found([RecordOf(call.Arg<LrclibQuery>())]));
        lrclib.SearchTextAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(LrclibResponse.NotFound);
        lrclib.GetByIdAsync(Arg.Any<long>(), Arg.Any<CancellationToken>()).Returns(LrclibResponse.NotFound);

        _factory = new WaveMpWebApplicationFactory(
            "wavemp_tests_service_media_folder_safety",
            freshDatabase: true,
            mediaPath: _media.Path,
            settings: new Dictionary<string, string?>
            {
                ["Lyrics:RequestInterval"] = "00:00:00",
                ["Lyrics:MaxRetryDelay"] = "00:00:00",
            },
            lrclib: lrclib);
        _admin = await _factory.CreateAdminClientAsync();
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
    public async Task Scan_and_every_job_twice_never_change_a_file_of_the_media_folder()
    {
        IReadOnlyDictionary<string, string> before = Snapshot();
        HttpResponseMessage settings = await _admin.SendJsonAsync(
            "PATCH",
            "/api/v1/settings/library",
            """{ "fileWatcherEnabled": false, "downloadLyrics": true }""");
        settings.StatusCode.Should().Be(HttpStatusCode.OK, await settings.Content.ReadAsStringAsync());

        for (int round = 0; round < 2; round++)
        {
            HttpResponseMessage response = await _admin.PostAsync("/api/v1/scans", null);
            ScanDto queued = (await response.Content.ReadFromJsonAsync<ScanDto>(HttpClientExtensions.JsonOptions))!;
            (await _admin.WaitForScanAsync(queued.Id)).Status.Should().Be(JobRunStatusDto.Succeeded);
            PageDto<JobDto> jobs = await _admin.GetJsonAsync<PageDto<JobDto>>("/api/v1/jobs?limit=100");
            foreach (JobDto job in jobs.Items)
            {
                // Jobs that need a request of their own (organize) refuse to start; all others run.
                using HttpResponseMessage started = await _admin.PostAsync(
                    $"/api/v1/jobs/{JobPath(job.Id)}/runs",
                    null);
                await _admin.WaitForJobsIdleAsync();
            }
        }

        IReadOnlyDictionary<string, string> after = Snapshot();
        after.Should().Contain(before);
        after.Keys.Except(before.Keys).Should().OnlyContain(path => path.EndsWith(".lrc", StringComparison.Ordinal));
        after.Keys.Should().Contain("Band/Album/01 One.lrc", "the jobs ran and wrote new lyrics files");
        Directory.Exists(Path.Combine(_factory.DataPath, "library-images", "replaced")).Should().BeFalse();
        Directory.Exists(Path.Combine(_factory.DataPath, "lyrics", "replaced"))
            .Should().BeFalse("automatic processes never replace a lyrics file, so they keep no copies");
    }

    private static LrclibRecord RecordOf(LrclibQuery query)
    {
        return new LrclibRecord
        {
            Id = Math.Abs(query.TrackName.GetHashCode(StringComparison.Ordinal)),
            TrackName = query.TrackName,
            ArtistName = query.ArtistName,
            AlbumName = query.AlbumName,
            Duration = query.Duration?.TotalSeconds ?? 1,
            PlainLyrics = "Downloaded line",
            SyncedLyrics = "[00:00.10]Downloaded line",
        };
    }

    private static string JobPath(JobIdDto id)
    {
        return JsonSerializer.Serialize(id, HttpClientExtensions.JsonOptions).Trim('"');
    }

    /// <summary>
    /// The path and the SHA-256 of every file of the media folder.
    /// </summary>
    private Dictionary<string, string> Snapshot()
    {
        return Directory.EnumerateFiles(_media.Path, "*", SearchOption.AllDirectories)
            .ToDictionary(
                path => Path.GetRelativePath(_media.Path, path).Replace('\\', '/'),
                path => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))),
                StringComparer.Ordinal);
    }

    private Task AudioAsync(string path, string artist, string album, string title)
    {
        return TestMediaGenerator.CreateAudioAsync(
            _media.Combine(path),
            AudioFormat.Mp3,
            new TestTags { Artist = artist, AlbumArtist = artist, Album = album, Title = title });
    }
}
