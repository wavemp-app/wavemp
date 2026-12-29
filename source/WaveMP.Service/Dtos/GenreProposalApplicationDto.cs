namespace WaveMP.Service.Dtos;

/// <summary>
/// Result of applying proposed genres: one entry per track in the order of the request.
/// </summary>
public sealed class GenreProposalApplicationDto
{
    /// <summary>
    /// Number of tracks whose genre was written.
    /// </summary>
    public required int AppliedCount { get; init; }

    /// <summary>
    /// Number of tracks that were skipped: without proposal, without audio file, not writable or gone.
    /// </summary>
    public required int SkippedCount { get; init; }

    public required IReadOnlyList<GenreProposalApplicationTrackDto> Tracks { get; init; }
}

/// <summary>
/// What applying the proposed genre did with one track.
/// </summary>
public sealed class GenreProposalApplicationTrackDto
{
    public required Guid TrackId { get; init; }

    public required GenreProposalApplyOutcomeDto Outcome { get; init; }

    /// <summary>
    /// The genre that was proposed; null without a proposal.
    /// </summary>
    public string? Genre { get; init; }
}
