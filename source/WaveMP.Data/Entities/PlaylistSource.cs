namespace WaveMP.Data.Entities;

/// <summary>
/// The streaming service a playlist was imported from (see <see cref="Playlist.Source"/>). Another import of the same
/// playlist of the service updates the playlist instead of creating a second one.
/// </summary>
public enum PlaylistSource
{
    Spotify,

    AppleMusic,

    /// <summary>
    /// A YouTube playlist, the form YouTube Music keeps its playlists in, read through the YouTube Data API.
    /// </summary>
    YouTube,
}
