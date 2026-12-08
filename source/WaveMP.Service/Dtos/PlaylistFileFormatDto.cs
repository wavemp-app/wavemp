using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// Kind of an imported playlist file.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<PlaylistFileFormatDto>))]
public enum PlaylistFileFormatDto
{
    /// <summary>
    /// M3U or M3U8 playlist.
    /// </summary>
    M3u,

    /// <summary>
    /// Table with a header line, e.g. the export of a playlist export tool.
    /// </summary>
    Csv,

    /// <summary>
    /// XML export of the library of the Apple music app.
    /// </summary>
    AppleMusicLibrary,
}
