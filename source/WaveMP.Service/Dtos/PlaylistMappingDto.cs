namespace WaveMP.Service.Dtos;

/// <summary>
/// The table of an uploaded file read with a mapping: its columns with samples and the field each fills, and the first
/// songs the mapping gives, for a live preview.
/// </summary>
public sealed class PlaylistMappingDto
{
    /// <summary>
    /// Separator of a delimited table as read; null for JSON.
    /// </summary>
    public TableDelimiterDto? Delimiter { get; init; }

    /// <summary>
    /// Whether the first line of a delimited table names the columns; true for JSON.
    /// </summary>
    public required bool HasHeader { get; init; }

    /// <summary>
    /// Number of the rows of the table (without header line).
    /// </summary>
    public required int RowCount { get; init; }

    /// <summary>
    /// The columns in their order with the field each fills as applied.
    /// </summary>
    public required IReadOnlyList<PlaylistTableColumnDto> Columns { get; init; }

    /// <summary>
    /// The preset the mapping comes from: the one asked for, or without a mapping of the request the one that
    /// recognizes the table; null otherwise.
    /// </summary>
    public string? PresetId { get; init; }

    /// <summary>
    /// The presets that recognize the table by the names of its columns, the best first.
    /// </summary>
    public required IReadOnlyList<PlaylistImportPresetReferenceDto> DetectedPresets { get; init; }

    /// <summary>
    /// The first songs the mapping gives, in the order of the table.
    /// </summary>
    public required IReadOnlyList<MappedSongDto> Songs { get; init; }

    /// <summary>
    /// Number of all songs the mapping gives (rows with a title).
    /// </summary>
    public required int SongCount { get; init; }

    /// <summary>
    /// Number of the playlists of the songs: one per name of the column of the playlist, else one.
    /// </summary>
    public required int PlaylistCount { get; init; }

    /// <summary>
    /// Why the mapping cannot be imported; empty if it can.
    /// </summary>
    public required IReadOnlyList<MappingProblemDto> Problems { get; init; }

    /// <summary>
    /// Whether the preview of the import takes the mapping: it has no problems.
    /// </summary>
    public required bool CanImport { get; init; }
}
