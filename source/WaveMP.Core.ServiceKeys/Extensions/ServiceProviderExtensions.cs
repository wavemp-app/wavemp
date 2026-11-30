using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using WaveMP.Core.ServiceKeys.Definitions;
using WaveMP.Core.ServiceKeys.Imports;
using WaveMP.Core.ServiceKeys.Sources;

namespace WaveMP.Core.ServiceKeys.Extensions;

public static class ServiceProviderExtensions
{
    /// <summary>
    /// Moves keys that earlier versions kept in plain text in the server settings into the encrypted settings of
    /// services (see <see cref="LegacyServiceKeyImporter"/>) and warns about environment variables of a service that
    /// are only partly set. Call it after the migrations and after the folder of the Data Protection keys was prepared.
    /// </summary>
    public static async Task InitializeWaveMpServiceKeysAsync(
        this IServiceProvider services,
        CancellationToken cancellationToken = default)
    {
        await using AsyncServiceScope scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<LegacyServiceKeyImporter>().RunAsync(cancellationToken);

        IServiceKeyEnvironment environment = scope.ServiceProvider.GetRequiredService<IServiceKeyEnvironment>();
        ILogger logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>()
            .CreateLogger(typeof(ServiceProviderExtensions).FullName!);
        foreach (ServiceKeyDefinition definition in scope.ServiceProvider.GetRequiredService<ServiceKeyCatalog>()
            .Definitions
            .Where(environment.IsIncomplete))
        {
            logger.LogWarning(
                "Only some of the environment variables of {Service} are set ({Variables}); they are ignored and the "
                + "keys of the settings of services apply",
                definition.Service,
                string.Join(", ", definition.Fields.Select(field => field.EnvironmentVariable)));
        }
    }
}
