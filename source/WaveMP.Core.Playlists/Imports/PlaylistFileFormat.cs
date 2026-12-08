namespace WaveMP.Core.Playlists.Imports;

/// <summary>
/// The kinds of playlist files an import reads.
/// </summary>
public enum PlaylistFileFormat
{
    /// <summary>
    /// M3U or M3U8: one path or address per line, optionally with <c>#EXTINF</c> lines that name artist, title and
    /// duration.
    /// </summary>
    M3u,

    /// <summary>
    /// A table with a header line, e.g. the export of a playlist export tool: columns for title, artist and optionally
    /// album, duration and playlist.
    /// </summary>
    Csv,

    /// <summary>
    /// The XML export of the library of the Apple music app (a property list with the songs and the playlists).
    /// </summary>
    AppleMusicLibrary,
}
