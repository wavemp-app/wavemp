using WaveMP.Data.Entities;

namespace WaveMP.Data.Repositories;

/// <summary>
/// An imported playlist with its entries in their order.
/// </summary>
/// <param name="Playlist">The new playlist; with <paramref name="Replaces"/> the playlist of the same user and source
/// (<see cref="Playlist.Source"/>, <see cref="Playlist.SourceId"/>) that the import updates, with its id.</param>
/// <param name="Entries">Its entries.</param>
/// <param name="Replaces">Whether the import updates the playlist an earlier import of the same source created: its
/// name and its entries are replaced (entries that stay keep their id and the time they were added).</param>
public sealed record PlaylistImport(
    Playlist Playlist,
    IReadOnlyList<PlaylistImportEntry> Entries,
    bool Replaces = false);
