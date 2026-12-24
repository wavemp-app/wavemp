namespace WaveMP.Core.Playlists.Imports;

/// <summary>
/// A playlist of an import with its songs in their order.
/// </summary>
/// <param name="Name">The name of the playlist.</param>
/// <param name="Songs">Its songs; a song may appear more than once.</param>
/// <param name="Source">The playlist of a streaming service it was read from; another import of it updates the
/// playlist the first one created. <c>null</c> for a file.</param>
public sealed record ImportedPlaylist(
    string Name,
    IReadOnlyList<ImportedSong> Songs,
    ImportedPlaylistSource? Source = null);
