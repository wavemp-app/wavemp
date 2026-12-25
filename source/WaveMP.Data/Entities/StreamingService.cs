namespace WaveMP.Data.Entities;

/// <summary>
/// A streaming service or media server whose account a profile connects (see <see cref="StreamingConnection"/>).
/// Apple Music has no stored connection: on the web the browser signs in to it directly.
/// </summary>
public enum StreamingService
{
    Spotify,

    /// <summary>
    /// The Google account of a profile with read access to its YouTube playlists, for the import of the playlists of
    /// YouTube Music. WaveMP neither controls nor plays YouTube.
    /// </summary>
    YouTube,

    /// <summary>
    /// A Plex Media Server with the token of an account, for the import of its playlists.
    /// </summary>
    Plex,

    /// <summary>
    /// A Jellyfin server with an API key and the user whose playlists are imported.
    /// </summary>
    Jellyfin,

    /// <summary>
    /// An Emby server with an API key and the user whose playlists are imported.
    /// </summary>
    Emby,

    /// <summary>
    /// A server with the Subsonic or OpenSubsonic API (e.g. Navidrome) with the account of a user, for the import of
    /// its playlists.
    /// </summary>
    Subsonic,
}
