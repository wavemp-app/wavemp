using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// What an import does with a song.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<ImportSongStatusDto>))]
public enum ImportSongStatusDto
{
    /// <summary>
    /// The library has the song.
    /// </summary>
    InLibrary,

    /// <summary>
    /// The song is wanted already; the playlist gets the same wanted song.
    /// </summary>
    Wanted,

    /// <summary>
    /// The library does not have the song; it becomes a wanted song without file.
    /// </summary>
    Missing,
}
