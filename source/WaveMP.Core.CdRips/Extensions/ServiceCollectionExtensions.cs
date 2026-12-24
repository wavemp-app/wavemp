using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using WaveMP.Core.CdRips.Encodings;
using WaveMP.Core.CdRips.Files;
using WaveMP.Core.CdRips.Lookups;
using WaveMP.Core.CdRips.Options;
using WaveMP.Core.CdRips.Processing;
using WaveMP.Core.CdRips.Queues;
using WaveMP.Core.CdRips.Services;
using WaveMP.Core.Settings.Paths;

namespace WaveMP.Core.CdRips.Extensions;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers the ripped CDs: the rips with their WAV files in the folder <c>cd-rips</c> of the data folder
    /// (<see cref="ICdRipService"/>), their processing (lookup at MusicBrainz, FLAC with ffmpeg, hand-over to the
    /// import pipeline, front cover) and the worker that works off their queue in the background. Settings come from
    /// the section <c>CdRips</c>. Needs <c>AddWaveMpData</c>, <c>AddWaveMpSettings</c>, <c>AddWaveMpOnlineMetadata</c>,
    /// <c>AddWaveMpLibraryImages</c>, <c>AddWaveMpImports</c> and <c>AddWaveMpTranscoding</c> (ffmpeg).
    /// </summary>
    public static IServiceCollection AddWaveMpCdRips(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddOptions<CdRipOptions>()
            .BindConfiguration(CdRipOptions.SectionName)
            .Configure<IConfiguration, IServiceProvider>((options, configuration, provider) =>
            {
                options.StagingPath = DataPaths.Resolve(
                    configuration,
                    provider.GetService<IHostEnvironment>(),
                    CdRipOptions.FolderName);
            });

        services.AddSingleton<CdRipFiles>();
        services.AddSingleton<CdRipLocks>();
        services.AddSingleton<CdRipSignal>();
        services.AddSingleton<IFlacEncoder, FlacEncoder>();
        services.AddScoped<IDiscLookup, DiscLookup>();
        services.AddScoped<ICdRipService, CdRipService>();
        services.AddScoped<ICdRipProcessor, CdRipProcessor>();
        services.AddHostedService<CdRipWorker>();
        return services;
    }
}
