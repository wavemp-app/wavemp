using System.ComponentModel.DataAnnotations;

namespace WaveMP.Service.Dtos;

/// <summary>
/// The playlists of a streaming service to read for the preview of an import.
/// </summary>
public sealed class PreviewServicePlaylistsDto
{
    /// <summary>
    /// Their ids at the service, as the list of its playlists names them; at least one.
    /// </summary>
    [Required]
    [MinLength(1)]
    [MaxLength(500)]
    public required IReadOnlyList<string> PlaylistIds { get; init; }
}
