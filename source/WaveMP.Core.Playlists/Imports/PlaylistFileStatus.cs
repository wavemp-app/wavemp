namespace WaveMP.Core.Playlists.Imports;

public enum PlaylistFileStatus
{
    Ok,

    /// <summary>
    /// The file is none of the formats an import reads, or it is damaged.
    /// </summary>
    Unrecognized,

    /// <summary>
    /// The file has no playlist with a song.
    /// </summary>
    Empty,

    /// <summary>
    /// The file has more songs or playlists than an import takes.
    /// </summary>
    TooLarge,

    /// <summary>
    /// The mapping of the columns of a table cannot be imported: no column fills the title, or several fill the same
    /// field.
    /// </summary>
    InvalidMapping,
}
