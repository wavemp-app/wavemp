namespace WaveMP.Core.Playlists.Imports.Tables;

/// <summary>
/// Which field of WaveMP a column of a table fills.
/// </summary>
/// <param name="Column">The key of the column (<see cref="TableColumn.Key"/>).</param>
/// <param name="Field">The field.</param>
public sealed record ColumnMapping(string Column, PlaylistField Field);
