using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// Which wanted songs a list shows.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<WantedTrackStateDto>))]
public enum WantedTrackStateDto
{
    /// <summary>
    /// Songs that are still wanted.
    /// </summary>
    Wanted,

    /// <summary>
    /// Songs an admin marked as "will not be added".
    /// </summary>
    Declined,

    /// <summary>
    /// Songs with a possible match in the library that an admin has not decided on yet.
    /// </summary>
    PossibleMatches,
}
