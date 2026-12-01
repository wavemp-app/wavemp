namespace WaveMP.Core.Radio.Selections;

/// <summary>
/// Limits of a request for the next songs of a radio.
/// </summary>
public static class RadioLimits
{
    /// <summary>
    /// Most songs of the radio so far a request names; a longer radio is represented by its last songs.
    /// </summary>
    public const int MaxPlayedTracks = 500;

    /// <summary>
    /// Most songs the user skipped on the radio a request names.
    /// </summary>
    public const int MaxSkippedTracks = 500;

    /// <summary>
    /// Most songs a request excludes, e.g. the songs that already wait in the queue of the client.
    /// </summary>
    public const int MaxExcludedTracks = 500;

    /// <summary>
    /// Number of songs a request returns without a count.
    /// </summary>
    public const int DefaultCount = 10;

    /// <summary>
    /// Most songs one request returns.
    /// </summary>
    public const int MaxCount = 100;
}
