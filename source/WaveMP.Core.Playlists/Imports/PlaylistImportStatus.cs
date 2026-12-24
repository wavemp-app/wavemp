namespace WaveMP.Core.Playlists.Imports;

public enum PlaylistImportStatus
{
    Ok,

    /// <summary>
    /// The import has no playlist, or a playlist without songs.
    /// </summary>
    Empty,

    /// <summary>
    /// A name of a playlist is not valid.
    /// </summary>
    InvalidName,

    /// <summary>
    /// A song has no title.
    /// </summary>
    InvalidSong,

    /// <summary>
    /// The playlist of a service a playlist was read from is not valid, or two playlists name the same one.
    /// </summary>
    InvalidSource,

    /// <summary>
    /// A playlist has more songs than a playlist may have.
    /// </summary>
    Full,

    /// <summary>
    /// The import has more playlists or songs than an import takes.
    /// </summary>
    TooLarge,
}
