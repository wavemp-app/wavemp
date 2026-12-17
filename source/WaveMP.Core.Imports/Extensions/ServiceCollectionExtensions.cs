using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using WaveMP.Core.Imports.Files;
using WaveMP.Core.Imports.Folders;
using WaveMP.Core.Imports.Notifications;
using WaveMP.Core.Imports.Options;
using WaveMP.Core.Imports.Pipelines;
using WaveMP.Core.Imports.Queues;
using WaveMP.Core.Imports.Services;
using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Settings.Handlers;
using WaveMP.Core.Settings.Paths;

namespace WaveMP.Core.Imports.Extensions;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers the import pipeline: the uploads (<see cref="IImportService"/>) with their staging folder
    /// <c>imports</c> in the data folder, the pipeline itself (<see cref="IImportPipeline"/>) and the worker that
    /// works off its queue in the background, and the watcher of the import folder (<c>IMPORT_PATH</c>, default
    /// <c>/import</c>), which hands its complete files to the pipeline. Settings come from the section <c>Imports</c>.
    /// Changes of imports are told to nobody until the host registers an <see cref="IImportNotifier"/>. Needs
    /// <c>AddWaveMpData</c>, <c>AddWaveMpSettings</c>, <c>AddWaveMpMetadata</c>, <c>AddWaveMpScanning</c>,
    /// <c>AddWaveMpLibrary</c>, <c>AddWaveMpOrganizing</c> and <c>AddWaveMpOnlineMetadata</c>.
    /// </summary>
    public static IServiceCollection AddWaveMpImports(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddOptions<ImportOptions>()
            .BindConfiguration(ImportOptions.SectionName)
            .Configure<IConfiguration, IServiceProvider>((options, configuration, provider) =>
            {
                IHostEnvironment? environment = provider.GetService<IHostEnvironment>();
                options.StagingPath = DataPaths.Resolve(configuration, environment, ImportOptions.StagingFolderName);
                string folderPath = configuration[ImportOptions.FolderPathVariable] is { Length: > 0 } configured
                    ? configured
                    : ImportOptions.DefaultFolderPath;
                options.FolderPath = Path.GetFullPath(
                    folderPath,
                    environment?.ContentRootPath ?? Directory.GetCurrentDirectory());
            });

        services.TryAddSingleton<IImportNotifier, NullImportNotifier>();
        services.AddSingleton<ImportStaging>();
        services.AddSingleton<ImportUploadLocks>();
        services.AddSingleton<ImportSignal>();
        services.AddScoped<IImportService, ImportService>();
        services.AddScoped<IImportPipeline, ImportPipeline>();
        services.AddScoped<IImportQueueProcessor, ImportQueueProcessor>();
        services.AddHostedService<ImportWorker>();
        services.AddSingleton<ImportFolder>();
        services.AddScoped<ImportFolderIntake>();
        services.AddScoped<IImportFolderService, ImportFolderService>();
        services.AddSingleton<ImportFolderWatcher>();
        services.AddHostedService(provider => provider.GetRequiredService<ImportFolderWatcher>());
        services.AddSingleton<ISettingsChangeHandler<ImportFolderSettings>>(provider =>
            provider.GetRequiredService<ImportFolderWatcher>());
        return services;
    }
}
