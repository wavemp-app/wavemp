using System.ComponentModel.DataAnnotations;

namespace WaveMP.Service.Dtos;

/// <summary>
/// Playlists to import into the playlists of the current profile, e.g. those of a preview of a file the user chose.
/// </summary>
public sealed class ImportPlaylistsDto
{
    [Required]
    [MinLength(1)]
    [MaxLength(500)]
    public required IReadOnlyList<ImportPlaylistDto> Playlists { get; init; }
}
