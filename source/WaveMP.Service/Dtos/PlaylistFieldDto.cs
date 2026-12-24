using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// Field of WaveMP a column of an imported table fills.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<PlaylistFieldDto>))]
public enum PlaylistFieldDto
{
    /// <summary>
    /// The column is not read.
    /// </summary>
    Ignore,

    /// <summary>
    /// Title of the song; an import needs it.
    /// </summary>
    Title,

    /// <summary>
    /// Artists; several columns may fill them, and a value with escaped commas (A\, B, C) names several.
    /// </summary>
    Artists,

    Album,

    /// <summary>
    /// Album artist; the artist of a song whose row names no artist.
    /// </summary>
    AlbumArtist,

    /// <summary>
    /// Duration: milliseconds for a column whose name ends with "ms", [h:]m:ss, 157s, ISO 8601 or seconds.
    /// </summary>
    Duration,

    TrackNumber,

    /// <summary>
    /// Year, also from a date.
    /// </summary>
    Year,

    /// <summary>
    /// International Standard Recording Code.
    /// </summary>
    Isrc,

    /// <summary>
    /// Path or address of the file; finds the song in the library by its file.
    /// </summary>
    Path,

    /// <summary>
    /// Position of the song in its playlist; the songs are sorted by it.
    /// </summary>
    Position,

    /// <summary>
    /// Name of the playlist of the row; every name becomes a playlist of its own.
    /// </summary>
    Playlist,
}
