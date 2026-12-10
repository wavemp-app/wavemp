using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// Where earlier lyrics of a song were kept before they were replaced.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<LyricsVersionOriginDto>))]
public enum LyricsVersionOriginDto
{
    /// <summary>
    /// The lyrics file of the song in the media folder.
    /// </summary>
    File,

    /// <summary>
    /// The database, because the folder of the song could not be written when the lyrics were saved.
    /// </summary>
    Database,
}
