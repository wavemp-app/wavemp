using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// How two songs came to be marked as "not the same song": Split (one song was split into two) or Dismissed (the
/// admin dismissed the suggestion that they are duplicates).
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<TrackDistinctionOriginDto>))]
public enum TrackDistinctionOriginDto
{
    Split,
    Dismissed,
}
