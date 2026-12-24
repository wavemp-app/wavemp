namespace WaveMP.Core.Playlists.Imports.Tables;

/// <summary>
/// A table read with a mapping.
/// </summary>
/// <param name="Mapping">The mapping as it was applied: every column of the table once, in its order.</param>
/// <param name="Songs">The rows with a title, in the order of the table.</param>
/// <param name="Playlists">The playlists of the songs, in the order of their first song; within a playlist sorted by
/// position, if the rows name one.</param>
/// <param name="Problems">Why the mapping cannot be imported; empty if it can.</param>
public sealed record MappedTable(
    IReadOnlyList<ColumnMapping> Mapping,
    IReadOnlyList<MappedSong> Songs,
    IReadOnlyList<ImportedPlaylist> Playlists,
    IReadOnlyList<MappingProblem> Problems);
