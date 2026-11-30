using WaveMP.Core.ServiceKeys.Definitions;
using WaveMP.Core.ServiceKeys.Values;

namespace WaveMP.Core.ServiceKeys.Sources;

/// <summary>
/// The keys of services that come from environment variables (see
/// <see cref="ServiceKeyFieldDefinition.EnvironmentVariable"/>).
/// </summary>
public interface IServiceKeyEnvironment
{
    /// <summary>
    /// The values from the environment if every field of the service has its variable set, otherwise <c>null</c>:
    /// the environment only replaces the settings with complete keys.
    /// </summary>
    ServiceKeyValues? Read(ServiceKeyDefinition definition);

    /// <summary>
    /// Whether some but not all variables of the service are set; the environment is then ignored.
    /// </summary>
    bool IsIncomplete(ServiceKeyDefinition definition);
}
