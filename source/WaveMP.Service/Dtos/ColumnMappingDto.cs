using System.ComponentModel.DataAnnotations;

namespace WaveMP.Service.Dtos;

/// <summary>
/// The field a column of an imported table fills.
/// </summary>
public sealed class ColumnMappingDto
{
    /// <summary>
    /// The key of the column (PlaylistTableColumn.key); a key the table does not have is ignored.
    /// </summary>
    [Required]
    [StringLength(1024)]
    public required string Column { get; init; }

    [Required]
    public required PlaylistFieldDto Field { get; init; }
}
