namespace WaveMP.Service.Dtos;

/// <summary>
/// A preset of the playlist import: a mapping for a known kind of table, shipped with WaveMP for the export of a tool
/// or saved by the profile.
/// </summary>
public sealed class PlaylistImportPresetDto
{
    /// <summary>
    /// The id: a name such as exportify for a shipped preset, a GUID for a personal one.
    /// </summary>
    public required string Id { get; init; }

    public required string Name { get; init; }

    public required PlaylistImportPresetKindDto Kind { get; init; }

    public required PlaylistTableKindDto TableKind { get; init; }

    /// <summary>
    /// Separator it reads delimited tables with; null to detect it.
    /// </summary>
    public TableDelimiterDto? Delimiter { get; init; }

    /// <summary>
    /// Whether the tables have a header line; null to detect it. A preset of tables without header line names its
    /// columns by their numbers and is never detected.
    /// </summary>
    public bool? HasHeader { get; init; }

    /// <summary>
    /// The columns it knows; a table with all of them is recognized.
    /// </summary>
    public required IReadOnlyList<PlaylistImportPresetColumnDto> Columns { get; init; }

    /// <summary>
    /// Where the column layout of a shipped preset was checked (documentation or an example export of the tool);
    /// empty for a personal preset.
    /// </summary>
    public required IReadOnlyList<string> Sources { get; init; }
}
