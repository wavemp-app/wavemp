namespace WaveMP.Core.Merging.Duplicates;

/// <summary>
/// The outcome of marking two songs as "not the same song" or taking it back.
/// </summary>
public enum TrackDistinctionStatus
{
    Done,

    /// <summary>
    /// One of the songs does not exist.
    /// </summary>
    TrackNotFound,

    /// <summary>
    /// The two songs are one and the same.
    /// </summary>
    SameTrack,

    /// <summary>
    /// The two songs are not marked as "not the same song".
    /// </summary>
    NotMarked,
}
