namespace WaveMP.Core.Playlists.Imports;

/// <summary>
/// What an import does with a song.
/// </summary>
public enum SongImportStatus
{
    /// <summary>
    /// The library has the song; the playlist refers to it.
    /// </summary>
    InLibrary,

    /// <summary>
    /// The song is wanted already (by an earlier import); the playlist refers to that wanted song.
    /// </summary>
    Wanted,

    /// <summary>
    /// The library does not have the song; the import adds it as a wanted song without file.
    /// </summary>
    Missing,
}
