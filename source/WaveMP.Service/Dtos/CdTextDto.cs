using System.ComponentModel.DataAnnotations;
using WaveMP.Core.CdRips.Discs;
using WaveMP.Core.CdRips.Options;

namespace WaveMP.Service.Dtos;

/// <summary>
/// The CD-Text of a disc (the first language block); all fields are optional.
/// </summary>
public sealed class CdTextDto
{
    /// <summary>
    /// The title of the album.
    /// </summary>
    [StringLength(CdRipLimits.MaxTextLength)]
    public string? AlbumTitle { get; init; }

    /// <summary>
    /// The performer of the album.
    /// </summary>
    [StringLength(CdRipLimits.MaxTextLength)]
    public string? AlbumPerformer { get; init; }

    /// <summary>
    /// The texts of the tracks; each track at most once, tracks without text may be left out.
    /// </summary>
    [MaxLength(DiscToc.MaxTrackNumber)]
    public IReadOnlyList<CdTextTrackDto>? Tracks { get; init; }
}
