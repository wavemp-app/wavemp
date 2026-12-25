using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// A streaming service or media server playlists are imported from.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<PlaylistSourceServiceDto>))]
public enum PlaylistSourceServiceDto
{
    Spotify,

    AppleMusic,

    /// <summary>
    /// A YouTube playlist (YouTube Music).
    /// </summary>
    YouTube,

    /// <summary>
    /// A Plex Media Server.
    /// </summary>
    Plex,

    /// <summary>
    /// A Jellyfin server.
    /// </summary>
    Jellyfin,

    /// <summary>
    /// An Emby server.
    /// </summary>
    Emby,

    /// <summary>
    /// A server with the Subsonic or OpenSubsonic API (e.g. Navidrome).
    /// </summary>
    Subsonic,
}
