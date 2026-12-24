namespace WaveMP.Core.Playlists.LibraryImports;

/// <summary>
/// A playlist of a library file and what the import does with it.
/// </summary>
/// <param name="Name">Its name, as the playlist gets it.</param>
/// <param name="Status">Whether it is or was created or why it is left out.</param>
/// <param name="SongCount">Number of its songs.</param>
/// <param name="InLibraryCount">Number of its songs the library has.</param>
/// <param name="WantedCount">Number of its songs without file, which wait for their file as wanted songs.</param>
/// <param name="PlaylistId">The new playlist, for <see cref="LibraryImportPlaylistStatus.Imported"/>.</param>
public sealed record LibraryImportPlaylist(
    string Name,
    LibraryImportPlaylistStatus Status,
    int SongCount,
    int InLibraryCount,
    int WantedCount,
    Guid? PlaylistId = null);
