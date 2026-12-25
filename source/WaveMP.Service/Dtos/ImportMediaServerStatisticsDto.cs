using System.ComponentModel.DataAnnotations;

namespace WaveMP.Service.Dtos;

/// <summary>
/// The playlists of a media server whose ratings and plays are taken over, and which of them.
/// </summary>
public sealed class ImportMediaServerStatisticsDto
{
    /// <summary>
    /// Their ids at the server, as ListMediaServerImportPlaylists names them; at least one.
    /// </summary>
    [Required]
    [MinLength(1)]
    [MaxLength(500)]
    public required IReadOnlyList<string> PlaylistIds { get; init; }

    /// <summary>
    /// Whether the ratings are taken over (for the songs the profile has not rated).
    /// </summary>
    public bool Ratings { get; init; } = true;

    /// <summary>
    /// Whether the plays are taken over.
    /// </summary>
    public bool PlayCounts { get; init; } = true;
}
