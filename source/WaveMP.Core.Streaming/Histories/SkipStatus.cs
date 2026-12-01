namespace WaveMP.Core.Streaming.Histories;

/// <summary>
/// Result of reporting a skip.
/// </summary>
public enum SkipStatus
{
    Created,

    /// <summary>
    /// The track does not exist.
    /// </summary>
    TrackNotFound,

    /// <summary>
    /// The time of the skip lies in the future or too far in the past.
    /// </summary>
    InvalidSkippedAt,
}
