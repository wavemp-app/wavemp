using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// Sort key of the mood list; ties are sorted by name.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<MoodSortDto>))]
public enum MoodSortDto
{
    Name,
    TrackCount,
}
