namespace WaveMP.Core.StreamingServices.PlaylistImports;

/// <summary>
/// What a list of songs of a streaming service is.
/// </summary>
public enum ServicePlaylistKind
{
    /// <summary>
    /// A playlist of the account.
    /// </summary>
    Playlist,

    /// <summary>
    /// The saved songs of the account (Spotify: "Liked Songs"); it has no name of its own, clients name it.
    /// </summary>
    LikedSongs,
}
