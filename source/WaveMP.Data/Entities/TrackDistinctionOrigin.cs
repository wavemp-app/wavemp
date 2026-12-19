namespace WaveMP.Data.Entities;

/// <summary>
/// How two songs came to be marked as "not the same song" (see <see cref="TrackDistinction"/>). Stored as its name.
/// </summary>
public enum TrackDistinctionOrigin
{
    /// <summary>
    /// The admin split one song into two.
    /// </summary>
    Split,

    /// <summary>
    /// The admin dismissed the suggestion that the two songs are duplicates.
    /// </summary>
    Dismissed,
}
