using WaveMP.Core.Playlists.Imports.Tables;

namespace WaveMP.Core.Playlists.Imports;

/// <summary>
/// What a playlist file holds: the playlists of a fixed format, or a table whose columns are mapped first.
/// </summary>
/// <param name="Format">The kind of the file.</param>
/// <param name="DefaultName">The name of a playlist the file does not name: the file name without extension.</param>
/// <param name="Playlists">The playlists of a fixed format; <c>null</c> for a table.</param>
/// <param name="Table">The table of a CSV, TSV or JSON file; <c>null</c> for a fixed format.</param>
public sealed record PlaylistFileContent(
    PlaylistFileFormat Format,
    string DefaultName,
    IReadOnlyList<ImportedPlaylist>? Playlists,
    PlaylistTable? Table);
