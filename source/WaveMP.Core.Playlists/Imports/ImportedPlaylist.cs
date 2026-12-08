namespace WaveMP.Core.Playlists.Imports;

/// <summary>
/// A playlist of an import with its songs in their order.
/// </summary>
/// <param name="Name">The name of the playlist.</param>
/// <param name="Songs">Its songs; a song may appear more than once.</param>
public sealed record ImportedPlaylist(string Name, IReadOnlyList<ImportedSong> Songs);
