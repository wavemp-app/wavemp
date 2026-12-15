using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// Why the last radio the active device started could not start.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<RadioStartFailureDto>))]
public enum RadioStartFailureDto
{
    /// <summary>
    /// The radio found no songs to play.
    /// </summary>
    Empty,

    /// <summary>
    /// The songs of the radio could not be requested.
    /// </summary>
    Error,
}
