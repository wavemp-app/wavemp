namespace WaveMP.Core.CdRips.Discs;

/// <summary>
/// What is wrong with a table of contents.
/// </summary>
public enum DiscTocProblem
{
    /// <summary>
    /// The number of the first track is not between 1 and 99.
    /// </summary>
    FirstTrackOutOfRange,

    /// <summary>
    /// The table names no audio track.
    /// </summary>
    NoTracks,

    /// <summary>
    /// The number of the last track would be above 99.
    /// </summary>
    TooManyTracks,

    /// <summary>
    /// An offset is below 150 (the lead-in) or not larger than the one before it.
    /// </summary>
    OffsetsNotAscending,

    /// <summary>
    /// The lead-out does not start after the last track, or later than 100 minutes.
    /// </summary>
    LeadOutOutOfRange,
}
