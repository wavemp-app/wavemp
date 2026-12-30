using Microsoft.Extensions.Options;
using WaveMP.Core.Analysis.Extensions;
using WaveMP.Core.ArtistPictures.Extensions;
using WaveMP.Core.Autoplay.Extensions;
using WaveMP.Core.Backups.Extensions;
using WaveMP.Core.Caching.Extensions;
using WaveMP.Core.CdRips.Extensions;
using WaveMP.Core.Cleanup.Extensions;
using WaveMP.Core.Collection.Extensions;
using WaveMP.Core.Devices.Extensions;
using WaveMP.Core.Images.Extensions;
using WaveMP.Core.Imports.Extensions;
using WaveMP.Core.Jobs.Extensions;
using WaveMP.Core.Library.Extensions;
using WaveMP.Core.Lyrics.Extensions;
using WaveMP.Core.Merging.Extensions;
using WaveMP.Core.Metadata.Extensions;
using WaveMP.Core.OnlineMetadata.Extensions;
using WaveMP.Core.Organizing.Extensions;
using WaveMP.Core.Playlists.Extensions;
using WaveMP.Core.Radio.Extensions;
using WaveMP.Core.Recaps.Extensions;
using WaveMP.Core.Scanning.Extensions;
using WaveMP.Core.Scrobbling.Extensions;
using WaveMP.Core.SearchLinks.Extensions;
using WaveMP.Core.ServiceKeys.Extensions;
using WaveMP.Core.Settings.Extensions;
using WaveMP.Core.Streaming.Extensions;
using WaveMP.Core.StreamingServices.Extensions;
using WaveMP.Core.Themes.Extensions;
using WaveMP.Core.Transcoding.Extensions;
using WaveMP.Core.Trash.Extensions;
using WaveMP.Core.Users.Extensions;
using WaveMP.Core.Users.Pins;
using WaveMP.Data;
using WaveMP.Data.Extensions;
using WaveMP.Data.Options;
using WaveMP.Service.ApiKeys;
using WaveMP.Service.Extensions;
using WaveMP.Service.Hubs;
using WaveMP.Service.Keys;
using WaveMP.Service.Proxies;
using WaveMP.Service.Tokens;

namespace WaveMP.Service;

/// <summary>
/// Sets up the WaveMP web application for <c>Program.cs</c>. The integration tests start <c>Program.cs</c> itself
/// through <c>WebApplicationFactory</c>, so they run exactly the same configuration and startup.
/// </summary>
public static class WaveMpApplication
{
    // The web app routes on the client, so it answers the start page and every path whose first segment is not "api",
    // except paths that look like files (e.g. "/missing.js"). The first segment is a plain parameter on purpose: unlike
    // a catch-all, routing then leaves the fallback out of the "api" branch completely, so API routes keep the
    // framework's 404 and 405 (with an exact Allow header) responses. For the same reason, appsettings.json sets
    // "DisableStaticAssetNotFoundRuntimeFallback": it removes the catch-all that MapStaticAssets adds when running from
    // the build output (dotnet run, integration tests); the published image never has it.
    private const string WebAppStartPagePattern = "/";
    private const string WebAppFallbackPattern = "{segment:regex(^(?!api$)):nonfile}/{*path:nonfile}";
    private const string WebAppFile = "index.html";

    /// <summary>
    /// Registers all services, builds the application and configures the request pipeline.
    /// </summary>
    public static WebApplication Build(WebApplicationBuilder builder)
    {
        builder.Services.AddWaveMpJson();
        builder.Services.AddWaveMpProblemDetails();
        builder.Services.AddWaveMpControllers();
        builder.Services.AddWaveMpOpenApi();
        builder.Services.AddWaveMpData();
        builder.Services.AddWaveMpUsers();
        builder.Services.AddWaveMpSettings();
        builder.Services.AddWaveMpMetadata();
        builder.Services.AddWaveMpJobs();
        builder.Services.AddWaveMpScanning();
        builder.Services.AddWaveMpLibrary();
        builder.Services.AddWaveMpLyrics();
        builder.Services.AddWaveMpAnalysis();
        builder.Services.AddWaveMpOnlineMetadata();
        builder.Services.AddWaveMpCaching();
        builder.Services.AddWaveMpTrash();
        builder.Services.AddWaveMpLibraryImages();
        builder.Services.AddWaveMpPlaylists();
        builder.Services.AddWaveMpServiceKeys();
        builder.Services.AddWaveMpArtistPictures();
        builder.Services.AddWaveMpOrganizing();
        builder.Services.AddWaveMpImports();
        builder.Services.AddWaveMpCdRips();
        builder.Services.AddWaveMpMerging();
        builder.Services.AddWaveMpCleanup();
        builder.Services.AddWaveMpCollection();
        builder.Services.AddWaveMpAutoplay();
        builder.Services.AddWaveMpRadio();
        builder.Services.AddWaveMpStreaming();
        builder.Services.AddWaveMpStreamingServices();
        builder.Services.AddWaveMpDevices();
        builder.Services.AddWaveMpDeviceHub();
        builder.Services.AddWaveMpScrobbling();
        builder.Services.AddWaveMpSearchLinks();
        builder.Services.AddWaveMpTranscoding();
        builder.Services.AddWaveMpRecaps();
        builder.Services.AddWaveMpBackups();
        builder.Services.AddWaveMpThemes();
        builder.Services.AddWaveMpSubsonicApi();
        builder.Services.AddWaveMpDataProtection();
        builder.Services.AddWaveMpReverseProxy();
        builder.Services.AddWaveMpAuthentication();
        builder.Services.AddWaveMpRateLimits();
        builder.Services.AddHealthChecks()
            .AddDbContextCheck<WaveMpDbContext>("database");

        WebApplication app = builder.Build();

        // Before everything else, so that every part of the pipeline sees the address of the client behind a trusted
        // reverse proxy; the warning sees the request as it came.
        app.UseMiddleware<UntrustedProxyWarningMiddleware>();
        app.UseForwardedHeaders();

        // First, so that every response outside the API carries the policy, also error pages.
        app.UseWaveMpContentSecurityPolicy();
        app.UseExceptionHandler();
        // Before the authentication, so that its empty 401 and 403 responses become Problem Details as well.
        app.UseStatusCodePages();

        // Only the endpoints of signed media URLs (see SignedMediaAttribute) and the Subsonic API have a CORS policy;
        // preflight requests are answered before the authentication.
        app.UseCors();
        // Clients that sent too many wrong API keys are refused before their keys cost a lookup in the database.
        app.UseMiddleware<ApiKeyFailureLimitMiddleware>();
        app.UseAuthentication();
        app.UseAuthorization();
        // After the authorization, so the limits count signed-in profiles (see RateLimitPolicies).
        app.UseRateLimiter();

        app.MapStaticAssets();
        app.MapOpenApi();
        // Every action declares [Authorize] or [AllowAnonymous] itself; this is the safety net for a forgotten one.
        // No fallback policy: it would also apply to unknown API routes (404), 405 responses and the web app.
        app.MapControllers().RequireAuthorization();
        // WebSockets, Server-Sent Events and long polling; the client falls back on its own when a proxy blocks one.
        app.MapHub<DeviceHub>(DeviceHubDefaults.Path).RequireAuthorization(AuthorizationPolicies.DeviceHub);

        // Unknown API routes (404) and unsupported methods on API routes (405) are written as Problem Details by the
        // status code pages; all other routes return the web app.
        app.MapFallbackToFile(WebAppStartPagePattern, WebAppFile);
        app.MapFallbackToFile(WebAppFallbackPattern, WebAppFile);

        return app;
    }

    /// <summary>
    /// Validates the database and PIN configuration, exports the database and applies pending migrations, creates the
    /// built-in admin profile on the first start and applies <c>ADMIN_PIN</c> to it, loads the keys that sign the
    /// session tokens and the media URLs and the server settings, applies the placeholder genres of the library
    /// settings to the stored tracks, prepares the cache folder and the folder of the Data
    /// Protection keys, moves the keys of external services of earlier versions into the encrypted settings of
    /// services, loads the media sources, puts back what an interrupted organize run left half done, moves covers and
    /// artist pictures kept in the data folder next to the media files where that replaces no file, and plans the
    /// background jobs (they start to run once the application has started). Returns <c>false</c> if the
    /// configuration is invalid or the export before the migrations failed; the reason is logged.
    /// </summary>
    public static async Task<bool> InitializeAsync(WebApplication app, CancellationToken cancellationToken = default)
    {
        try
        {
            _ = app.Services.GetRequiredService<IOptions<DatabaseOptions>>().Value;
        }
        catch (OptionsValidationException exception)
        {
            app.Logger.LogCritical("Invalid database configuration: {Errors}", string.Join(" ", exception.Failures));
            return false;
        }

        try
        {
            _ = app.Services.GetRequiredService<IOptions<PinOptions>>().Value;
        }
        catch (OptionsValidationException exception)
        {
            // An admin PIN that cannot be applied must not leave the admin profile unprotected.
            app.Logger.LogCritical("Invalid PIN configuration: {Errors}", string.Join(" ", exception.Failures));
            return false;
        }

        try
        {
            _ = app.Services.GetRequiredService<IOptions<ReverseProxyOptions>>().Value;
        }
        catch (OptionsValidationException exception)
        {
            app.Logger.LogCritical(
                "Invalid reverse proxy configuration: {Errors}",
                string.Join(" ", exception.Failures));
            return false;
        }

        // Before every migration of a database with data, the database is exported; without an export, no migration.
        if (!await app.Services.MigrateWaveMpDatabaseWithBackupAsync(cancellationToken))
        {
            return false;
        }

        // Changes of the stored data that need the rules of the service, after the migrations that added them.
        await app.Services.UpgradeWaveMpLibraryAsync(cancellationToken);

        await app.Services.InitializeWaveMpUsersAsync(cancellationToken);
        await app.Services.GetRequiredService<SigningKeyStore>().InitializeAsync(cancellationToken);
        await app.Services.InitializeWaveMpStreamingAsync(cancellationToken);
        await app.Services.InitializeWaveMpSettingsAsync(cancellationToken);
        // Needs the library settings: a track with a placeholder genre such as Music has no genre.
        await app.Services.ApplyWaveMpPlaceholderGenresAsync(cancellationToken);
        await app.Services.InitializeWaveMpCacheAsync(cancellationToken);
        await app.Services.InitializeWaveMpPlaylistsAsync(cancellationToken);
        await app.Services.InitializeWaveMpOnlineMetadataAsync(cancellationToken);
        await app.Services.InitializeWaveMpAvatarsAsync(cancellationToken);
        await app.Services.InitializeWaveMpArtistPicturesAsync(cancellationToken);
        await app.Services.InitializeWaveMpThemesAsync(cancellationToken);
        DataProtectionKeys.PrepareFolder(
            DataProtectionKeys.ResolveFolder(app.Configuration, app.Environment),
            app.Logger);
        // Needs the keys of the folder above: moves keys of earlier versions into the encrypted settings of services.
        await app.Services.InitializeWaveMpServiceKeysAsync(cancellationToken);
        await app.Services.InitializeWaveMpMediaSourcesAsync(cancellationToken);
        await app.Services.InitializeWaveMpOrganizingAsync(cancellationToken);
        // Needs the media sources and runs before the jobs, so no scan reads the folders while pictures move there.
        // Once after the update: the pictures of albums and artists get their fixed names before the first scan.
        await app.Services.UpgradeWaveMpAlbumPicturesAsync(cancellationToken);
        await app.Services.UpgradeWaveMpArtistPicturesAsync(cancellationToken);
        await app.Services.MoveWaveMpLibraryImagesAsync(cancellationToken);
        await app.Services.MoveWaveMpArtistPicturesAsync(cancellationToken);
        await app.Services.InitializeWaveMpJobsAsync(cancellationToken);
        return true;
    }
}
