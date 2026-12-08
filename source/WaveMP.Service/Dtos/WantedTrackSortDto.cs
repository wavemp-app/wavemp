using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// Sort key of the list of wanted songs.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<WantedTrackSortDto>))]
public enum WantedTrackSortDto
{
    /// <summary>
    /// When the song was wanted for the first time.
    /// </summary>
    CreatedAt,

    Title,

    Artist,

    /// <summary>
    /// Number of playlist entries that want the song.
    /// </summary>
    Wishes,
}
