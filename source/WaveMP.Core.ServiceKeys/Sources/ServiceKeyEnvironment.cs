using Microsoft.Extensions.Configuration;
using WaveMP.Core.ServiceKeys.Definitions;
using WaveMP.Core.ServiceKeys.Values;

namespace WaveMP.Core.ServiceKeys.Sources;

internal sealed class ServiceKeyEnvironment(IConfiguration configuration) : IServiceKeyEnvironment
{
    public ServiceKeyValues? Read(ServiceKeyDefinition definition)
    {
        if (!definition.HasEnvironmentVariables)
        {
            return null;
        }

        Dictionary<ServiceKeyField, string> values = [];
        foreach (ServiceKeyFieldDefinition field in definition.Fields)
        {
            if (Variable(field) is not { } value)
            {
                return null;
            }

            values[field.Field] = value;
        }

        return new ServiceKeyValues(values);
    }

    public bool IsIncomplete(ServiceKeyDefinition definition)
    {
        if (!definition.HasEnvironmentVariables)
        {
            return false;
        }

        int set = definition.Fields.Count(field => Variable(field) is not null);
        return set > 0 && set < definition.Fields.Count;
    }

    private string? Variable(ServiceKeyFieldDefinition field)
    {
        return field.EnvironmentVariable is { } name
            && configuration[name] is { } value
            && !string.IsNullOrWhiteSpace(value)
            ? value.Trim()
            : null;
    }
}
