namespace WaveMP.Data.Entities;

/// <summary>
/// The streaming service or media server a playlist was imported from (see <see cref="Playlist.Source"/>). Another
/// import of the same playlist of the service updates the playlist instead of creating a second one.
/// </summary>
public enum PlaylistSource
{
    Spotify,

    AppleMusic,

    /// <summary>
    /// A YouTube playlist, the form YouTube Music keeps its playlists in, read through the YouTube Data API.
    /// </summary>
    YouTube,

    /// <summary>
    /// A playlist of a Plex Media Server; its id names the server and the playlist.
    /// </summary>
    Plex,

    /// <summary>
    /// A playlist of a Jellyfin server; its id names the server and the playlist.
    /// </summary>
    Jellyfin,

    /// <summary>
    /// A playlist of an Emby server; its id names the server and the playlist.
    /// </summary>
    Emby,

    /// <summary>
    /// A playlist of a server with the Subsonic API; its id names the server, the account and the playlist.
    /// </summary>
    Subsonic,
}
