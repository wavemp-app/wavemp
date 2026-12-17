using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using WaveMP.Core.Imports.Files;
using WaveMP.Core.Imports.Notifications;
using WaveMP.Core.Imports.Options;
using WaveMP.Core.Imports.Pipelines;
using WaveMP.Core.Imports.Queues;
using WaveMP.Core.Imports.Services;
using WaveMP.Core.Settings.Paths;

namespace WaveMP.Core.Imports.Extensions;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers the import pipeline: the uploads (<see cref="IImportService"/>) with their staging folder
    /// <c>imports</c> in the data folder, the pipeline itself (<see cref="IImportPipeline"/>) and the worker that
    /// works off its queue in the background. Settings come from the section <c>Imports</c>. Changes of imports are
    /// told to nobody until the host registers an <see cref="IImportNotifier"/>. Needs <c>AddWaveMpData</c>,
    /// <c>AddWaveMpSettings</c>, <c>AddWaveMpMetadata</c>, <c>AddWaveMpScanning</c>, <c>AddWaveMpLibrary</c>,
    /// <c>AddWaveMpOrganizing</c> and <c>AddWaveMpOnlineMetadata</c>.
    /// </summary>
    public static IServiceCollection AddWaveMpImports(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddOptions<ImportOptions>()
            .BindConfiguration(ImportOptions.SectionName)
            .Configure<IConfiguration, IServiceProvider>((options, configuration, provider) =>
                options.StagingPath = DataPaths.Resolve(
                    configuration,
                    provider.GetService<IHostEnvironment>(),
                    ImportOptions.StagingFolderName));

        services.TryAddSingleton<IImportNotifier, NullImportNotifier>();
        services.AddSingleton<ImportStaging>();
        services.AddSingleton<ImportUploadLocks>();
        services.AddSingleton<ImportSignal>();
        services.AddScoped<IImportService, ImportService>();
        services.AddScoped<IImportPipeline, ImportPipeline>();
        services.AddScoped<IImportQueueProcessor, ImportQueueProcessor>();
        services.AddHostedService<ImportWorker>();
        return services;
    }
}
