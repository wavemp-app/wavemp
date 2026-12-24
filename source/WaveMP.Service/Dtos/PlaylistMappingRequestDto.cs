using System.ComponentModel.DataAnnotations;

namespace WaveMP.Service.Dtos;

/// <summary>
/// How the table of an uploaded file is read and mapped. Everything is optional: without it the server detects the
/// separator and the header line and proposes a mapping (the preset that recognizes the table, else the usual names
/// of its columns).
/// </summary>
public sealed class PlaylistMappingRequestDto
{
    /// <summary>
    /// Separator of a delimited table; detected without one.
    /// </summary>
    public TableDelimiterDto? Delimiter { get; init; }

    /// <summary>
    /// Whether the first line of a delimited table names the columns; detected without it.
    /// </summary>
    public bool? HasHeader { get; init; }

    /// <summary>
    /// A preset to apply instead of columns; its separator and header line, where it names them, replace delimiter and
    /// hasHeader.
    /// </summary>
    [StringLength(64)]
    public string? PresetId { get; init; }

    /// <summary>
    /// The field of each column; columns it does not name are ignored. Without it (and without presetId) the
    /// proposed mapping applies.
    /// </summary>
    [MaxLength(1000)]
    public IReadOnlyList<ColumnMappingDto>? Columns { get; init; }
}
