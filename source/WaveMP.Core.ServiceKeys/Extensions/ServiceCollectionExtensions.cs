using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WaveMP.Core.ServiceKeys.Definitions;
using WaveMP.Core.ServiceKeys.Imports;
using WaveMP.Core.ServiceKeys.Protection;
using WaveMP.Core.ServiceKeys.Services;
using WaveMP.Core.ServiceKeys.Sources;

namespace WaveMP.Core.ServiceKeys.Extensions;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers the settings of services: the keys of external services of the server and of the profiles, stored
    /// encrypted, the environment variables that replace them and the provider the features read them from. The tests
    /// of the keys come from the projects that talk to the services (<see cref="Testers.IServiceKeyTester"/>). Needs
    /// <c>AddWaveMpData</c> and Data Protection.
    /// </summary>
    public static IServiceCollection AddWaveMpServiceKeys(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton(ServiceKeyCatalog.Default);
        services.TryAddSingleton<IServiceKeyEnvironment, ServiceKeyEnvironment>();
        services.TryAddSingleton<IServiceKeyProtector, ServiceKeyProtector>();
        services.TryAddSingleton<IServiceKeyProvider, ServiceKeyProvider>();
        services.TryAddSingleton<ServiceKeyEnvironmentTestResults>();
        services.TryAddScoped<IServiceKeyService, ServiceKeyService>();
        services.TryAddScoped<LegacyServiceKeyImporter>();
        return services;
    }
}
