using System.ComponentModel.DataAnnotations;
using WaveMP.Core.OnlineMetadata.Genres;

namespace WaveMP.Service.Dtos;

/// <summary>
/// Applies the proposed genres of several tracks at once.
/// </summary>
public sealed class ApplyGenreProposalsDto
{
    /// <summary>
    /// The tracks; duplicates count once, tracks without an open proposal are reported as NoProposal.
    /// </summary>
    [Required]
    [Length(1, IGenreProposalService.MaxTracks)]
    public required IReadOnlyList<Guid> TrackIds { get; init; }
}
