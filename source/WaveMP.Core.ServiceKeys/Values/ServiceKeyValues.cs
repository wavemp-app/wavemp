using System.Collections.ObjectModel;
using WaveMP.Core.ServiceKeys.Definitions;

namespace WaveMP.Core.ServiceKeys.Values;

/// <summary>
/// The values of the keys of a service, e.g. API key and shared secret. Secrets: <see cref="ToString"/> never shows
/// them, so they cannot end up in a log by accident.
/// </summary>
public sealed class ServiceKeyValues
{
    private readonly ReadOnlyDictionary<ServiceKeyField, string> _values;

    public ServiceKeyValues(IReadOnlyDictionary<ServiceKeyField, string> values)
    {
        _values = new ReadOnlyDictionary<ServiceKeyField, string>(
            values.Where(value => !string.IsNullOrEmpty(value.Value))
                .ToDictionary(value => value.Key, value => value.Value));
    }

    /// <summary>
    /// The fields that have a value.
    /// </summary>
    public IReadOnlyCollection<ServiceKeyField> Fields => _values.Keys;

    /// <summary>
    /// The value of the field, or <c>null</c> if it has none.
    /// </summary>
    public string? this[ServiceKeyField field] => _values.GetValueOrDefault(field);

    /// <summary>
    /// The value of the field.
    /// </summary>
    /// <exception cref="KeyNotFoundException">The field has no value.</exception>
    public string Get(ServiceKeyField field)
    {
        return _values.TryGetValue(field, out string? value)
            ? value
            : throw new KeyNotFoundException($"The keys have no value for {field}.");
    }

    /// <summary>
    /// Whether every field of the definition has a value.
    /// </summary>
    public bool IsComplete(ServiceKeyDefinition definition)
    {
        return definition.Fields.All(field => _values.ContainsKey(field.Field));
    }

    public IReadOnlyDictionary<ServiceKeyField, string> ToDictionary()
    {
        return _values;
    }

    public override string ToString()
    {
        return $"{nameof(ServiceKeyValues)} ({string.Join(", ", _values.Keys)}; values hidden)";
    }
}
