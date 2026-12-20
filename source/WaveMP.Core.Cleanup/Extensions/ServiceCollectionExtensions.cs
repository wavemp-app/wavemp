using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WaveMP.Core.Cleanup.Options;
using WaveMP.Core.Cleanup.Plans;
using WaveMP.Core.Cleanup.Services;

namespace WaveMP.Core.Cleanup.Extensions;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers the clean-up of the library (<see cref="ILibraryCleanupService"/>) with settings from the section
    /// <c>Cleanup</c>. Needs <c>AddWaveMpData</c>, <c>AddWaveMpSettings</c>, <c>AddWaveMpMetadata</c>,
    /// <c>AddWaveMpScanning</c>, <c>AddWaveMpLibrary</c>, <c>AddWaveMpLyrics</c>, <c>AddWaveMpImages</c>,
    /// <c>AddWaveMpCaching</c>, <c>AddWaveMpTrash</c> and <c>AddWaveMpImports</c>.
    /// </summary>
    public static IServiceCollection AddWaveMpCleanup(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddOptions<LibraryCleanupOptions>().BindConfiguration(LibraryCleanupOptions.SectionName);

        services.AddSingleton<CleanupPlanCache>();
        services.AddScoped<ICleanupPlanner, CleanupPlanner>();
        services.AddScoped<ILibraryCleanupService, LibraryCleanupService>();

        return services;
    }
}
