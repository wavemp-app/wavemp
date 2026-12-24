namespace WaveMP.Core.Playlists.LibraryImports;

public enum LibraryImportStatus
{
    Ok,

    /// <summary>
    /// The file is no library file of the Apple music app or of iTunes, or it is damaged.
    /// </summary>
    Unrecognized,

    /// <summary>
    /// The file has no song.
    /// </summary>
    Empty,

    /// <summary>
    /// The file has more songs or plays than an import takes.
    /// </summary>
    TooLarge,
}
