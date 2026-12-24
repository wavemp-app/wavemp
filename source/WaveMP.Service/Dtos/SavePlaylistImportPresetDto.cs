using System.ComponentModel.DataAnnotations;

namespace WaveMP.Service.Dtos;

/// <summary>
/// Saves the mapping of an uploaded table as a personal preset: the mapped columns by their names (by their numbers
/// for a table without header line), with separator and header line.
/// </summary>
public sealed class SavePlaylistImportPresetDto
{
    /// <summary>
    /// Name of the preset: 1 to 100 characters after removing the spaces at its ends, without control characters.
    /// </summary>
    [Required]
    public required string Name { get; init; }

    /// <summary>
    /// The mapping as for a mapping preview; one column must fill the title.
    /// </summary>
    [Required]
    public required PlaylistMappingRequestDto Mapping { get; init; }
}
