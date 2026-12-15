using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// Whether the tracks of a selection have the same value in a field.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<MetadataValueStateDto>))]
public enum MetadataValueStateDto
{
    /// <summary>
    /// All tracks have the same value, also when none has a value; the value is given.
    /// </summary>
    Same,

    /// <summary>
    /// At least two tracks have different values; clients show a placeholder such as "Different values".
    /// </summary>
    Different,
}
