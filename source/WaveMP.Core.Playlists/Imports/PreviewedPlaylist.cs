namespace WaveMP.Core.Playlists.Imports;

/// <summary>
/// A playlist of a file with what an import would do with each of its songs.
/// </summary>
/// <param name="Playlist">The playlist as the file names it.</param>
/// <param name="Songs">For each song in its order, whether the library has it.</param>
public sealed record PreviewedPlaylist(ImportedPlaylist Playlist, IReadOnlyList<SongResolution> Songs);
