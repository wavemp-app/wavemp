using System.ComponentModel.DataAnnotations;
using WaveMP.Core.CdRips.Discs;

namespace WaveMP.Service.Dtos;

/// <summary>
/// The table of contents of the audio session of a CD and its CD-Text, as a desktop app reads them. All offsets are in
/// sectors (1/75 second) and include the 150 sectors of the lead-in, as libdiscid reports them; a data track of an
/// enhanced CD is left out, and leadOutOffset is the end of the audio session.
/// </summary>
public sealed class CreateCdRipDto
{
    /// <summary>
    /// The number of the first audio track, usually 1.
    /// </summary>
    [Required]
    [Range(1, DiscToc.MaxTrackNumber)]
    public required int? FirstTrack { get; init; }

    /// <summary>
    /// The start of the lead-out: the end of the last audio track.
    /// </summary>
    [Required]
    [Range(DiscToc.LeadInSectors + 1, DiscToc.MaxLeadOutOffset)]
    public required int? LeadOutOffset { get; init; }

    /// <summary>
    /// The start of each audio track in their order, from the first track on; each larger than the one before and at
    /// least 150.
    /// </summary>
    [Required]
    [MinLength(1)]
    [MaxLength(DiscToc.MaxTrackNumber)]
    public required IReadOnlyList<int> TrackOffsets { get; init; }

    /// <summary>
    /// The CD-Text of the disc, if it has one; the fallback for the tags when MusicBrainz does not know the disc.
    /// </summary>
    public CdTextDto? CdText { get; init; }
}
