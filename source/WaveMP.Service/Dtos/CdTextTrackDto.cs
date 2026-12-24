using System.ComponentModel.DataAnnotations;
using WaveMP.Core.CdRips.Discs;
using WaveMP.Core.CdRips.Options;

namespace WaveMP.Service.Dtos;

/// <summary>
/// The CD-Text of a track.
/// </summary>
public sealed class CdTextTrackDto
{
    /// <summary>
    /// The number of the track on the disc.
    /// </summary>
    [Required]
    [Range(1, DiscToc.MaxTrackNumber)]
    public required int? Number { get; init; }

    /// <summary>
    /// The title of the track.
    /// </summary>
    [StringLength(CdRipLimits.MaxTextLength)]
    public string? Title { get; init; }

    /// <summary>
    /// The performer of the track; without one, the performer of the album counts.
    /// </summary>
    [StringLength(CdRipLimits.MaxTextLength)]
    public string? Performer { get; init; }
}
