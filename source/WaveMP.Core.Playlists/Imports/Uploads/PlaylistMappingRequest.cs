using WaveMP.Core.Playlists.Imports.Tables;

namespace WaveMP.Core.Playlists.Imports.Uploads;

/// <summary>
/// How the table of an upload is read and mapped.
/// </summary>
/// <param name="Options">Separator and header line; detected where <c>null</c>.</param>
/// <param name="PresetId">A preset to apply; its separator and header line, if it names them, replace those of
/// <paramref name="Options"/>, and its columns replace <paramref name="Columns"/>.</param>
/// <param name="Columns">The mapping of the user; <c>null</c> for the proposed one (the preset that recognizes the
/// table, else the usual names of its columns).</param>
public sealed record PlaylistMappingRequest(
    TableOptions Options,
    string? PresetId = null,
    IReadOnlyList<ColumnMapping>? Columns = null)
{
    public static readonly PlaylistMappingRequest Proposed = new(TableOptions.Detect);
}
