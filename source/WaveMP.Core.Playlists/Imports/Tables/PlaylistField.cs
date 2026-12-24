namespace WaveMP.Core.Playlists.Imports.Tables;

/// <summary>
/// The fields of WaveMP a column of an imported table can fill.
/// </summary>
public enum PlaylistField
{
    /// <summary>
    /// The column is not read.
    /// </summary>
    Ignore,

    /// <summary>
    /// The title of the song; an import needs it.
    /// </summary>
    Title,

    /// <summary>
    /// The artists; several columns may name them, and a value with escaped commas (<c>A\, B, C</c>) names several.
    /// </summary>
    Artists,

    Album,

    /// <summary>
    /// The album artist; the artist of a song whose row names no artist.
    /// </summary>
    AlbumArtist,

    /// <summary>
    /// The duration: milliseconds for a column whose name ends with "ms", <c>[h:]m:ss</c>, <c>157s</c>, ISO 8601
    /// (<c>PT2M37S</c>) or seconds.
    /// </summary>
    Duration,

    TrackNumber,

    /// <summary>
    /// The year, also from a date such as <c>2013-05-17</c>.
    /// </summary>
    Year,

    /// <summary>
    /// The International Standard Recording Code.
    /// </summary>
    Isrc,

    /// <summary>
    /// The path or address of the file, which finds the song in the library by its file.
    /// </summary>
    Path,

    /// <summary>
    /// The position of the song in its playlist; the songs are sorted by it.
    /// </summary>
    Position,

    /// <summary>
    /// The name of the playlist of the row; every name becomes a playlist of its own.
    /// </summary>
    Playlist,
}
