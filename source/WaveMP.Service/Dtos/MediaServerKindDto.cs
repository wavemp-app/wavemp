using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// A kind of self-hosted media server whose playlists a profile imports.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<MediaServerKindDto>))]
public enum MediaServerKindDto
{
    /// <summary>
    /// Plex Media Server, connected with the server address and the token of the account (X-Plex-Token).
    /// </summary>
    Plex,

    /// <summary>
    /// Jellyfin, connected with the server address, an API key and the name of the user whose playlists are read.
    /// </summary>
    Jellyfin,

    /// <summary>
    /// Emby (same API as Jellyfin), connected with the server address, an API key and the name of the user.
    /// </summary>
    Emby,

    /// <summary>
    /// Navidrome and other servers with the Subsonic or OpenSubsonic API, connected with the server address, user name
    /// and password.
    /// </summary>
    Subsonic,
}
