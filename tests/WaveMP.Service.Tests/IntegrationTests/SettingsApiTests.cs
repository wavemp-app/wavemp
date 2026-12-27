using System.Net;
using System.Net.Http.Json;
using AwesomeAssertions;
using WaveMP.Service.Dtos;
using WaveMP.Service.Tests.IntegrationTests.Extensions;

namespace WaveMP.Service.Tests.IntegrationTests;

[TestFixture]
[Category("Integration")]
public class SettingsApiTests
{
    private const string DatabaseName = "wavemp_tests_service_settings";
    private const string InvalidDatabaseName = "wavemp_tests_service_settings_invalid";
    private const string CacheDatabaseName = "wavemp_tests_service_settings_cache";
    private const string InvalidCacheDatabaseName = "wavemp_tests_service_settings_cache_invalid";
    private const string TranscodingDatabaseName = "wavemp_tests_service_settings_transcoding";
    private const string InvalidTranscodingDatabaseName = "wavemp_tests_service_settings_transcoding_invalid";

    [Test]
    public async Task LibrarySettings_OfANewInstallation_AreTheDefaults()
    {
        await using WaveMpWebApplicationFactory factory = new(DatabaseName, freshDatabase: true);
        using HttpClient admin = await factory.CreateAdminClientAsync();

        LibrarySettingsDto settings = await admin.GetJsonAsync<LibrarySettingsDto>("/api/v1/settings/library");

        settings.ScanIntervalMinutes.Should().Be(360);
        settings.FileWatcherEnabled.Should().BeTrue();
        settings.AudioExtensions.Should().Contain(["mp3", "flac", "m4a", "opus"]);
        settings.VideoExtensions.Should().Contain(["mp4", "mkv"]);
        settings.ImageExtensions.Should().Contain(["jpg", "png"]);
        settings.DownloadLyrics.Should().BeFalse();
        settings.PlaceholderGenres.Should().Equal("Music", "Other", "Unknown", "Misc", "Default", "None");
        await factory.DeleteDatabaseAsync();
    }

    [Test]
    public async Task UpdateLibrarySettings_WithValidValues_NormalizesThemAndKeepsThemOverARestart()
    {
        LibrarySettingsDto updated;
        await using (WaveMpWebApplicationFactory first = new(DatabaseName, freshDatabase: true))
        {
            using HttpClient admin = await first.CreateAdminClientAsync();
            HttpResponseMessage response = await admin.PatchAsJsonAsync(
                "/api/v1/settings/library",
                new
                {
                    scanIntervalMinutes = 720,
                    fileWatcherEnabled = false,
                    audioExtensions = new[] { " .MP3", "Flac", "mp3" },
                    placeholderGenres = new[] { " Music ", "MUSIC", "Sonstiges" },
                },
                HttpClientExtensions.JsonOptions);
            response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
            updated = (await response.Content.ReadFromJsonAsync<LibrarySettingsDto>(HttpClientExtensions.JsonOptions))!;
        }

        await using WaveMpWebApplicationFactory second = new(DatabaseName);
        using HttpClient restarted = await second.CreateAdminClientAsync();
        LibrarySettingsDto loaded = await restarted.GetJsonAsync<LibrarySettingsDto>("/api/v1/settings/library");

        updated.ScanIntervalMinutes.Should().Be(720);
        updated.FileWatcherEnabled.Should().BeFalse();
        updated.AudioExtensions.Should().Equal("mp3", "flac");
        updated.VideoExtensions.Should().Contain("mkv");
        updated.PlaceholderGenres.Should().Equal("Music", "Sonstiges");
        loaded.Should().BeEquivalentTo(updated);
        (await restarted.GetJsonAsync<PageDto<JobDto>>("/api/v1/jobs")).Items
            .Single(job => job.Id == JobIdDto.LibraryScan).IntervalMinutes
            .Should().Be(720);
        await second.DeleteDatabaseAsync();
    }

    [TestCase("{\"scanIntervalMinutes\":5}", "scanIntervalMinutes")]
    [TestCase("{\"scanIntervalMinutes\":1441}", "scanIntervalMinutes")]
    [TestCase("{\"audioExtensions\":[\"mp-3\"]}", "audioExtensions")]
    [TestCase("{\"audioExtensions\":[\"mp3\",\"mp4\"]}", "videoExtensions")]
    [TestCase("{\"imageExtensions\":[\"jpg\",\"mkv\"]}", "imageExtensions")]
    [TestCase("{\"audioExtensions\":[],\"videoExtensions\":[]}", "audioExtensions")]
    public async Task UpdateLibrarySettings_WithInvalidValues_ReportsTheField(string body, string field)
    {
        await using WaveMpWebApplicationFactory factory = new(InvalidDatabaseName, freshDatabase: true);
        using HttpClient admin = await factory.CreateAdminClientAsync();

        HttpResponseMessage response = await admin.SendJsonAsync("PATCH", "/api/v1/settings/library", body);
        LibrarySettingsDto unchanged = await admin.GetJsonAsync<LibrarySettingsDto>("/api/v1/settings/library");

        IReadOnlyList<ValidationErrorDto> errors = await response.ShouldBeValidationProblemAsync();
        errors.Select(error => error.Field).Should().Contain(field);
        unchanged.ScanIntervalMinutes.Should().Be(360);
        unchanged.AudioExtensions.Should().Contain("mp3");
        await factory.DeleteDatabaseAsync();
    }

    [Test]
    public async Task UpdateLibrarySettings_TooLongPlaceholderGenre_ReportsTheFieldWithItsMaximum()
    {
        await using WaveMpWebApplicationFactory factory = new(InvalidDatabaseName, freshDatabase: true);
        using HttpClient admin = await factory.CreateAdminClientAsync();

        HttpResponseMessage response = await admin.PatchAsJsonAsync(
            "/api/v1/settings/library",
            new { placeholderGenres = new[] { "Music", new string('x', 129) } },
            HttpClientExtensions.JsonOptions);

        IReadOnlyList<ValidationErrorDto> errors = await response.ShouldBeValidationProblemAsync();
        errors.Should().ContainSingle(error => error.Field == "placeholderGenres")
            .Which.Code.Should().Be(ValidationErrorCodeDto.MaxLength);
        (await admin.GetJsonAsync<LibrarySettingsDto>("/api/v1/settings/library")).PlaceholderGenres
            .Should().Contain("Music").And.HaveCount(6);
        await factory.DeleteDatabaseAsync();
    }

    [Test]
    public async Task CacheSettings_OfANewInstallation_AreTheDefaults()
    {
        await using WaveMpWebApplicationFactory factory = new(CacheDatabaseName, freshDatabase: true);
        using HttpClient admin = await factory.CreateAdminClientAsync();

        CacheSettingsDto settings = await admin.GetJsonAsync<CacheSettingsDto>("/api/v1/settings/cache");

        settings.MaxSizeMegabytes.Should().Be(2000);
        await factory.DeleteDatabaseAsync();
    }

    [Test]
    public async Task UpdateCacheSettings_WithValidValue_KeepsItOverARestartAndLimitsTheCache()
    {
        CacheSettingsDto updated;
        CacheSettingsDto unchanged;
        await using (WaveMpWebApplicationFactory first = new(CacheDatabaseName, freshDatabase: true))
        {
            using HttpClient admin = await first.CreateAdminClientAsync();
            HttpResponseMessage response = await admin.PatchAsJsonAsync(
                "/api/v1/settings/cache",
                new { maxSizeMegabytes = 5000 },
                HttpClientExtensions.JsonOptions);
            response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
            updated = (await response.Content.ReadFromJsonAsync<CacheSettingsDto>(HttpClientExtensions.JsonOptions))!;
            HttpResponseMessage empty = await admin.SendJsonAsync("PATCH", "/api/v1/settings/cache", "{}");
            unchanged = (await empty.Content.ReadFromJsonAsync<CacheSettingsDto>(HttpClientExtensions.JsonOptions))!;
        }

        await using WaveMpWebApplicationFactory second = new(CacheDatabaseName);
        using HttpClient restarted = await second.CreateAdminClientAsync();
        CacheSettingsDto loaded = await restarted.GetJsonAsync<CacheSettingsDto>("/api/v1/settings/cache");
        CacheUsageDto usage = await restarted.GetJsonAsync<CacheUsageDto>("/api/v1/cache");

        updated.MaxSizeMegabytes.Should().Be(5000);
        unchanged.MaxSizeMegabytes.Should().Be(5000);
        loaded.MaxSizeMegabytes.Should().Be(5000);
        usage.MaxSizeBytes.Should().Be(5_000_000_000);
        await second.DeleteDatabaseAsync();
    }

    [TestCase("{\"maxSizeMegabytes\":99}")]
    [TestCase("{\"maxSizeMegabytes\":1000001}")]
    [TestCase("{\"maxSizeMegabytes\":\"big\"}")]
    public async Task UpdateCacheSettings_WithInvalidValue_ReportsTheField(string body)
    {
        await using WaveMpWebApplicationFactory factory = new(InvalidCacheDatabaseName, freshDatabase: true);
        using HttpClient admin = await factory.CreateAdminClientAsync();

        HttpResponseMessage response = await admin.SendJsonAsync("PATCH", "/api/v1/settings/cache", body);
        CacheSettingsDto unchanged = await admin.GetJsonAsync<CacheSettingsDto>("/api/v1/settings/cache");

        IReadOnlyList<ValidationErrorDto> errors = await response.ShouldBeValidationProblemAsync();
        errors.Select(error => error.Field).Should().Contain("maxSizeMegabytes");
        unchanged.MaxSizeMegabytes.Should().Be(2000);
        await factory.DeleteDatabaseAsync();
    }

    [Test]
    public async Task TranscodingSettings_OfANewInstallation_AreTheDefaults()
    {
        await using WaveMpWebApplicationFactory factory = new(TranscodingDatabaseName, freshDatabase: true);
        using HttpClient admin = await factory.CreateAdminClientAsync();

        HttpResponseMessage response = await admin.GetAsync("/api/v1/settings/transcoding");

        string content = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(HttpStatusCode.OK, content);
        content.Should().Contain("\"hardwareAcceleration\":\"Auto\"");
        TranscodingSettingsDto settings =
            (await response.Content.ReadFromJsonAsync<TranscodingSettingsDto>(HttpClientExtensions.JsonOptions))!;
        settings.Should().BeEquivalentTo(new TranscodingSettingsDto
        {
            HardwareAcceleration = HardwareAccelerationModeDto.Auto,
            MaxParallelJobs = 2,
            MaxVideoHeight = 1080,
            AudioBitrateKbps = 256,
        });
        await factory.DeleteDatabaseAsync();
    }

    [Test]
    public async Task UpdateTranscodingSettings_WithValidValues_KeepsThemOverARestart()
    {
        TranscodingSettingsDto updated;
        await using (WaveMpWebApplicationFactory first = new(TranscodingDatabaseName, freshDatabase: true))
        {
            using HttpClient admin = await first.CreateAdminClientAsync();
            HttpResponseMessage response = await admin.SendJsonAsync(
                "PATCH",
                "/api/v1/settings/transcoding",
                """{ "hardwareAcceleration": "Off", "maxParallelJobs": 4, "maxVideoHeight": 720 }""");
            response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
            updated = (await response.Content.ReadFromJsonAsync<TranscodingSettingsDto>(
                HttpClientExtensions.JsonOptions))!;
        }

        await using WaveMpWebApplicationFactory second = new(TranscodingDatabaseName);
        using HttpClient restarted = await second.CreateAdminClientAsync();
        TranscodingSettingsDto loaded =
            await restarted.GetJsonAsync<TranscodingSettingsDto>("/api/v1/settings/transcoding");

        TranscodingSettingsDto expected = new()
        {
            HardwareAcceleration = HardwareAccelerationModeDto.Off,
            MaxParallelJobs = 4,
            MaxVideoHeight = 720,
            AudioBitrateKbps = 256,
        };
        updated.Should().BeEquivalentTo(expected);
        loaded.Should().BeEquivalentTo(expected);
        await second.DeleteDatabaseAsync();
    }

    [TestCase("{\"maxParallelJobs\":0}", "maxParallelJobs")]
    [TestCase("{\"maxParallelJobs\":9}", "maxParallelJobs")]
    [TestCase("{\"maxVideoHeight\":1000}", "maxVideoHeight")]
    [TestCase("{\"audioBitrateKbps\":100}", "audioBitrateKbps")]
    [TestCase("{\"hardwareAcceleration\":\"Always\"}", "hardwareAcceleration")]
    public async Task UpdateTranscodingSettings_WithInvalidValue_ReportsTheField(string body, string field)
    {
        await using WaveMpWebApplicationFactory factory =
            new(InvalidTranscodingDatabaseName, freshDatabase: true);
        using HttpClient admin = await factory.CreateAdminClientAsync();

        HttpResponseMessage response = await admin.SendJsonAsync("PATCH", "/api/v1/settings/transcoding", body);
        TranscodingSettingsDto unchanged =
            await admin.GetJsonAsync<TranscodingSettingsDto>("/api/v1/settings/transcoding");

        IReadOnlyList<ValidationErrorDto> errors = await response.ShouldBeValidationProblemAsync();
        errors.Select(error => error.Field).Should().Contain(field);
        unchanged.MaxParallelJobs.Should().Be(2);
        unchanged.MaxVideoHeight.Should().Be(1080);
        await factory.DeleteDatabaseAsync();
    }
}
