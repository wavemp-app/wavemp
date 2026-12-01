namespace WaveMP.Core.Radio.Services;

/// <summary>
/// Outcome of a request for the songs of a radio.
/// </summary>
public enum RadioStatus
{
    /// <summary>
    /// The songs were chosen; there may be none if the library has no matching song.
    /// </summary>
    Ok,

    /// <summary>
    /// The profile does not exist (any more).
    /// </summary>
    UserNotFound,

    /// <summary>
    /// The genre, mood, artist, album or song of the radio does not exist.
    /// </summary>
    SeedNotFound,
}
