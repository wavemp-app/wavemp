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
    /// Table with any separator, with or without header line, e.g. the export of a playlist export tool; its columns
    /// are mapped.
    /// </summary>
    Csv,

    /// <summary>
    /// XML export of the library of the Apple music app.
    /// </summary>
    AppleMusicLibrary,

    /// <summary>
    /// Table separated by tabs; its columns are mapped.
    /// </summary>
    Tsv,

    /// <summary>
    /// JSON with an array of songs; its values are mapped by their paths.
    /// </summary>
    Json,

    /// <summary>
    /// Playlist of Windows Media Player.
    /// </summary>
    Wpl,

    /// <summary>
    /// ASX playlist of Windows Media Player.
    /// </summary>
    Asx,

    /// <summary>
    /// PLS playlist of Winamp and other players.
    /// </summary>
    Pls,

    /// <summary>
    /// B4S playlist of Winamp.
    /// </summary>
    B4s,

    /// <summary>
    /// Playlist of Zune.
    /// </summary>
    Zpl,

    /// <summary>
    /// XSPF playlist.
    /// </summary>
    Xspf,

    /// <summary>
    /// JSPF playlist, the JSON form of XSPF.
    /// </summary>
    Jspf,

    /// <summary>
    /// Playlists of the connected Spotify account.
    /// </summary>
    Spotify,

    /// <summary>
    /// Playlists of the library of the user at Apple Music.
    /// </summary>
    AppleMusic,

    /// <summary>
    /// Playlists of the connected YouTube account, the playlists of YouTube Music.
    /// </summary>
    YouTube,

    /// <summary>
    /// Playlists of the connected Plex Media Server.
    /// </summary>
    Plex,

    /// <summary>
    /// Playlists of the connected Jellyfin server.
    /// </summary>
    Jellyfin,

    /// <summary>
    /// Playlists of the connected Emby server.
    /// </summary>
    Emby,

    /// <summary>
    /// Playlists of the connected server with the Subsonic or OpenSubsonic API (e.g. Navidrome).
    /// </summary>
    Subsonic,
}
