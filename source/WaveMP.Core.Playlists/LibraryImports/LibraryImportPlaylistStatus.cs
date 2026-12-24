namespace WaveMP.Core.Playlists.LibraryImports;

/// <summary>
/// What an import of a library file does with one of its playlists.
/// </summary>
public enum LibraryImportPlaylistStatus
{
    /// <summary>
    /// The preview: the import creates the playlist.
    /// </summary>
    New,

    /// <summary>
    /// The import created the playlist.
    /// </summary>
    Imported,

    /// <summary>
    /// The profile has a playlist of this name already (e.g. from an earlier import); it is left out.
    /// </summary>
    Exists,

    /// <summary>
    /// The playlist has more songs than a playlist may have, or the import reached the most playlists or songs it
    /// takes; it is left out.
    /// </summary>
    TooLarge,

    /// <summary>
    /// The import did not take over the playlists.
    /// </summary>
    Skipped,
}
