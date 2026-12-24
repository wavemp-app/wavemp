namespace WaveMP.Core.Playlists.Imports.Tables;

/// <summary>
/// A table of songs read from a CSV, TSV or JSON file, before its columns are mapped to the fields of WaveMP.
/// </summary>
/// <param name="Format">The kind of the file: <see cref="PlaylistFileFormat.Csv"/>,
/// <see cref="PlaylistFileFormat.Tsv"/> or <see cref="PlaylistFileFormat.Json"/>.</param>
/// <param name="Delimiter">The separator of a delimited table; <c>null</c> for JSON.</param>
/// <param name="HasHeader">Whether the first line of a delimited table names the columns; <c>true</c> for JSON.</param>
/// <param name="Columns">The columns in their order.</param>
/// <param name="Rows">The rows; per row and column (by index of <paramref name="Columns"/>) its values, empty if it
/// has none. A delimited table has at most one value per cell, a JSON array of values gives several.</param>
public sealed record PlaylistTable(
    PlaylistFileFormat Format,
    TableDelimiter? Delimiter,
    bool HasHeader,
    IReadOnlyList<TableColumn> Columns,
    IReadOnlyList<IReadOnlyList<IReadOnlyList<string>>> Rows)
{
    /// <summary>
    /// Number of the values of a column kept as samples.
    /// </summary>
    public const int SampleCount = 3;

    /// <summary>
    /// Longest sample value; longer ones are cut.
    /// </summary>
    public const int SampleMaxLength = 200;

    /// <summary>
    /// The first values of the column at the index that have content, cut to <see cref="SampleMaxLength"/>.
    /// </summary>
    internal static IReadOnlyList<string> SamplesOf(IEnumerable<IReadOnlyList<IReadOnlyList<string>>> rows, int column)
    {
        return [.. rows
            .Select(row => column < row.Count ? string.Join(", ", row[column]) : string.Empty)
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Take(SampleCount)
            .Select(value => value.Length > SampleMaxLength ? value[..SampleMaxLength] : value)];
    }
}
