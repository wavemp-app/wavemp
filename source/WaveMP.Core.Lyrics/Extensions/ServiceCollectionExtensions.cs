using System.Net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WaveMP.Core.Jobs.Definitions;
using WaveMP.Core.Jobs.Extensions;
using WaveMP.Core.Lyrics.Downloads;
using WaveMP.Core.Lyrics.Files;
using WaveMP.Core.Lyrics.Jobs;
using WaveMP.Core.Lyrics.Lookups;
using WaveMP.Core.Lyrics.Options;
using WaveMP.Core.Lyrics.Saving;
using WaveMP.Core.Lyrics.Searches;
using WaveMP.Core.Lyrics.Services;
using WaveMP.Core.Lyrics.Uploads;
using WaveMP.Core.Lyrics.Versions;
using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Settings.Handlers;
using WaveMP.Core.Settings.Paths;

namespace WaveMP.Core.Lyrics.Extensions;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers the lyrics: reading them from lyrics files, the database and tags, the download from LRCLIB (settings
    /// from the section <c>Lyrics</c>), its stored results and the job <c>lyrics-download</c>, which is started after
    /// scans and when the download is switched on. Needs <c>AddWaveMpData</c>, <c>AddWaveMpSettings</c>,
    /// <c>AddWaveMpMetadata</c>, <c>AddWaveMpJobs</c> and <c>AddWaveMpScanning</c>. Copies of replaced lyrics files
    /// are kept in the folder <c>lyrics/replaced</c> of the data folder.
    /// </summary>
    public static IServiceCollection AddWaveMpLyrics(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddOptions<LyricsOptions>()
            .BindConfiguration(LyricsOptions.SectionName)
            .Configure<IConfiguration, IServiceProvider>((options, configuration, provider) =>
                options.RootPath = DataPaths.Resolve(
                    configuration,
                    provider.GetService<IHostEnvironment>(),
                    LyricsOptions.FolderName));

        // Scoped: replacing a lyrics file records the checked copy of the old one in the database.
        services.AddScoped<ILyricsFileArchive, LyricsFileArchive>();
        services.AddScoped<ILyricsFileStore, LyricsFileStore>();
        services.AddScoped<ILyricsService, LyricsService>();

        services.AddSingleton<LrclibRequestPacer>();
        services.AddSingleton<ILrclibClient>(provider =>
        {
            LyricsOptions options = provider.GetRequiredService<IOptions<LyricsOptions>>().Value;
            return new LrclibClient(
                CreateHttpClient(options),
                provider.GetRequiredService<LrclibRequestPacer>(),
                options.PublishChallengeTimeout,
                provider.GetRequiredService<ILogger<LrclibClient>>());
        });
        services.AddScoped<LyricsSaver>();
        services.AddScoped<ILyricsSearchService, LyricsSearchService>();
        services.AddScoped<ILyricsUploader, LyricsUploader>();
        services.AddScoped<ILyricsDownloader, LyricsDownloader>();
        services.AddScoped<ILyricsDownloadRunner, LyricsDownloadRunner>();
        services.AddScoped<ILyricsLookupService, LyricsLookupService>();
        services.AddScoped<ILyricsVersions, LyricsVersions>();

        services.AddWaveMpJob<LyricsDownloadJob>(JobIds.LyricsDownload);

        // Scoped like the settings service that calls it, because starting a job needs the database.
        services.AddScoped<ISettingsChangeHandler<LibrarySettings>, LyricsDownloadSettingsHandler>();

        return services;
    }

    /// <summary>
    /// The HTTP client of LRCLIB for the lifetime of the service; connections are renewed regularly, so changes of
    /// DNS apply.
    /// </summary>
    private static HttpClient CreateHttpClient(LyricsOptions options)
    {
        SocketsHttpHandler handler = new()
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(15),
            AutomaticDecompression = DecompressionMethods.All,
        };
        HttpClient client = new(handler)
        {
            BaseAddress = options.LrclibUrl,
            Timeout = options.RequestTimeout,
        };
        foreach (System.Net.Http.Headers.ProductInfoHeaderValue product in LrclibClient.UserAgent)
        {
            client.DefaultRequestHeaders.UserAgent.Add(product);
        }

        return client;
    }
}
