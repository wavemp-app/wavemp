using WaveMP.Data.Entities;

namespace WaveMP.Core.ServiceKeys.Definitions;

/// <summary>
/// An external service whose keys are kept in the settings of services: who they belong to and which values they have.
/// </summary>
/// <param name="Service">The service.</param>
/// <param name="Scope">Whether the keys belong to the server or to each profile.</param>
/// <param name="Fields">The values, in the order the settings show them.</param>
public sealed record ServiceKeyDefinition(
    ExternalService Service,
    ServiceKeyScope Scope,
    IReadOnlyList<ServiceKeyFieldDefinition> Fields)
{
    /// <summary>
    /// Whether every value can come from an environment variable; only then can the environment replace the settings.
    /// </summary>
    public bool HasEnvironmentVariables =>
        Fields.Count > 0 && Fields.All(entry => entry.EnvironmentVariable is not null);

    public ServiceKeyFieldDefinition? Find(ServiceKeyField field)
    {
        return Fields.FirstOrDefault(definition => definition.Field == field);
    }
}
