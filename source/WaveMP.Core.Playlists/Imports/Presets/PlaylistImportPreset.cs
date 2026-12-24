using WaveMP.Core.Playlists.Imports.Tables;

namespace WaveMP.Core.Playlists.Imports.Presets;

/// <summary>
/// A mapping for a known kind of table: the export of a playlist export tool that comes with WaveMP, or a mapping a
/// profile saved.
/// </summary>
/// <param name="Id">The id: the name of the data file for a shipped preset (e.g. <c>exportify</c>), a GUID for a
/// personal one.</param>
/// <param name="Name">The name to show, e.g. "Exportify (Spotify)".</param>
/// <param name="Kind">Shipped or personal.</param>
/// <param name="Json">Whether it is for JSON files; otherwise for CSV and TSV.</param>
/// <param name="Delimiter">The separator it reads delimited tables with; <c>null</c> to detect it.</param>
/// <param name="HasHeader">Whether the tables have a header line; <c>null</c> to detect it. A preset of tables
/// without header line names its columns by their numbers and is never detected.</param>
/// <param name="Columns">The columns it knows. A table is recognized if it has all of them.</param>
/// <param name="Sources">Where the column layout of a shipped preset was checked (documentation or an example export
/// of the tool); empty for a personal preset.</param>
public sealed record PlaylistImportPreset(
    string Id,
    string Name,
    PresetKind Kind,
    bool Json,
    TableDelimiter? Delimiter,
    bool? HasHeader,
    IReadOnlyList<PresetColumn> Columns,
    IReadOnlyList<string> Sources);
