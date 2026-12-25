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
    /// A table with any separator, with or without header line, e.g. the export of a playlist export tool; its columns
    /// are mapped to the fields of WaveMP.
    /// </summary>
    Csv,

    /// <summary>
    /// The XML export of the library of the Apple music app (a property list with the songs and the playlists).
    /// </summary>
    AppleMusicLibrary,

    /// <summary>
    /// A table separated by tabs; mapped like <see cref="Csv"/>.
    /// </summary>
    Tsv,

    /// <summary>
    /// JSON with an array of songs; its values are mapped by their paths, e.g. <c>track.artists[].name</c>.
    /// </summary>
    Json,

    /// <summary>
    /// A playlist of Windows Media Player.
    /// </summary>
    Wpl,

    /// <summary>
    /// An ASX playlist of Windows Media Player.
    /// </summary>
    Asx,

    /// <summary>
    /// A PLS playlist of Winamp and other players.
    /// </summary>
    Pls,

    /// <summary>
    /// A B4S playlist of Winamp.
    /// </summary>
    B4s,

    /// <summary>
    /// A playlist of Zune.
    /// </summary>
    Zpl,

    /// <summary>
    /// An XSPF playlist (XML Shareable Playlist Format).
    /// </summary>
    Xspf,

    /// <summary>
    /// A JSPF playlist, the JSON form of XSPF.
    /// </summary>
    Jspf,

    /// <summary>
    /// Playlists of a connected Spotify account, read through the Spotify Web API.
    /// </summary>
    Spotify,

    /// <summary>
    /// Playlists of the library of the user at Apple Music, read through the Apple Music API.
    /// </summary>
    AppleMusic,

    /// <summary>
    /// Playlists of a connected YouTube account (those of YouTube Music), read through the YouTube Data API.
    /// </summary>
    YouTube,

    /// <summary>
    /// Playlists of a connected Plex Media Server, read through its API.
    /// </summary>
    Plex,

    /// <summary>
    /// Playlists of a connected Jellyfin server, read through its API.
    /// </summary>
    Jellyfin,

    /// <summary>
    /// Playlists of a connected Emby server, read through its API.
    /// </summary>
    Emby,

    /// <summary>
    /// Playlists of a connected server with the Subsonic or OpenSubsonic API (e.g. Navidrome).
    /// </summary>
    Subsonic,
}
