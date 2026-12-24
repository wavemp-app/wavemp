namespace WaveMP.Service.Dtos;

/// <summary>
/// A column of an imported table.
/// </summary>
public sealed class PlaylistTableColumnDto
{
    /// <summary>
    /// What a mapping names the column by: its number from 1 in a delimited table, its path in a JSON file (e.g.
    /// track.artists[].name; ../name for a field of the object around the songs).
    /// </summary>
    public required string Key { get; init; }

    /// <summary>
    /// Name of the column in the header line, or its path in a JSON file; null without header line.
    /// </summary>
    public string? Name { get; init; }

    /// <summary>
    /// The first values of the column.
    /// </summary>
    public required IReadOnlyList<string> Samples { get; init; }

    /// <summary>
    /// The field the column fills in this mapping.
    /// </summary>
    public required PlaylistFieldDto Field { get; init; }
}
