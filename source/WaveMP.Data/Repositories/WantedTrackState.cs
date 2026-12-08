namespace WaveMP.Data.Repositories;

/// <summary>
/// Which wanted songs a list shows.
/// </summary>
public enum WantedTrackState
{
    /// <summary>
    /// The songs the admin has not marked as "will not be added".
    /// </summary>
    Wanted,

    /// <summary>
    /// The songs the admin marked as "will not be added".
    /// </summary>
    Declined,

    /// <summary>
    /// The songs with a possible match in the library that waits for the admin, marked or not.
    /// </summary>
    PossibleMatches,
}
