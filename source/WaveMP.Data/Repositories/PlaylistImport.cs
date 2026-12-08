using WaveMP.Data.Entities;

namespace WaveMP.Data.Repositories;

/// <summary>
/// An imported playlist with its entries in their order.
/// </summary>
/// <param name="Playlist">The new playlist.</param>
/// <param name="Entries">Its entries.</param>
public sealed record PlaylistImport(Playlist Playlist, IReadOnlyList<PlaylistImportEntry> Entries);
