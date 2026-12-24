using WaveMP.Data.Projections;

namespace WaveMP.Core.Playlists.Imports;

/// <summary>
/// A playlist of a file or a service with what an import would do with each of its songs.
/// </summary>
/// <param name="Playlist">The playlist as the file names it; for a playlist an earlier import of the same source
/// created, under the name it has now.</param>
/// <param name="Songs">For each song in its order, whether the library has it.</param>
/// <param name="Existing">The playlist an earlier import of the same source created, which an import updates;
/// <c>null</c> if the import creates a new one.</param>
public sealed record PreviewedPlaylist(
    ImportedPlaylist Playlist,
    IReadOnlyList<SongResolution> Songs,
    LinkedPlaylistRow? Existing = null)
{
    /// <summary>
    /// The songs the import takes from the library.
    /// </summary>
    public int InLibraryCount => Songs.Count(song => song.Status == SongImportStatus.InLibrary);

    /// <summary>
    /// The songs the import keeps as wanted songs: those wanted already and the new ones.
    /// </summary>
    public int WantedCount => Songs.Count - InLibraryCount;

    /// <summary>
    /// The wanted songs that the library may have under other tags; an admin decides on them.
    /// </summary>
    public int PossibleMatchCount => Songs.Count(song =>
        song.Status != SongImportStatus.InLibrary && song.PossibleTrackIds.Count > 0);
}
