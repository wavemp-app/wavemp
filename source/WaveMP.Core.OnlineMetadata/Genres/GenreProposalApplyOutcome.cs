namespace WaveMP.Core.OnlineMetadata.Genres;

/// <summary>
/// What applying the proposed genre did with one track.
/// </summary>
public enum GenreProposalApplyOutcome
{
    /// <summary>
    /// The genre was written into the audio file.
    /// </summary>
    Applied,

    /// <summary>
    /// The track has no open proposal (any more), e.g. because it got a genre meanwhile; nothing was written.
    /// </summary>
    NoProposal,

    /// <summary>
    /// The track has a video only; tags are never written to videos.
    /// </summary>
    NoAudio,

    /// <summary>
    /// The audio file cannot be written; the proposal stays.
    /// </summary>
    NotWritable,

    /// <summary>
    /// The track does not exist (any more).
    /// </summary>
    NotFound,
}

/// <summary>
/// One track of applying proposals.
/// </summary>
/// <param name="TrackId">Id of the track.</param>
/// <param name="Outcome">What happened.</param>
/// <param name="Genre">The genre that was proposed; <c>null</c> without a proposal.</param>
public sealed record GenreProposalApplyItem(Guid TrackId, GenreProposalApplyOutcome Outcome, string? Genre);

/// <summary>
/// The result of applying proposals, one item per track in the order of the request.
/// </summary>
public sealed record GenreProposalApplyResult(IReadOnlyList<GenreProposalApplyItem> Items)
{
    public int AppliedCount => Items.Count(item => item.Outcome == GenreProposalApplyOutcome.Applied);

    public int SkippedCount => Items.Count - AppliedCount;
}
