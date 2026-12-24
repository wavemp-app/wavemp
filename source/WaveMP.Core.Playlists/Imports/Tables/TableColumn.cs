namespace WaveMP.Core.Playlists.Imports.Tables;

/// <summary>
/// A column of an imported table.
/// </summary>
/// <param name="Key">What a mapping names the column by: its number from 1 in a delimited table, its path in a JSON
/// file (e.g. <c>track.artists[].name</c>; <c>../name</c> for a field of the object around the records).</param>
/// <param name="Name">The name of the column in the header line, or its path in a JSON file; <c>null</c> for a
/// delimited table without header line.</param>
/// <param name="Samples">The first values of the column, for the user to recognize it.</param>
public sealed record TableColumn(string Key, string? Name, IReadOnlyList<string> Samples);
