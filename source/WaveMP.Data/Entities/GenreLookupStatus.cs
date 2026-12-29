namespace WaveMP.Data.Entities;

/// <summary>
/// The result of looking up the missing genre of a track online. Stored as its name.
/// </summary>
public enum GenreLookupStatus
{
    /// <summary>
    /// A genre was found; it waits as a proposal in the review inbox until an admin applies or dismisses it.
    /// </summary>
    Proposed,

    /// <summary>
    /// No service knows a genre for the track; it is looked up again after a while.
    /// </summary>
    NotFound,

    /// <summary>
    /// The proposal was written into the audio file of the track.
    /// </summary>
    Applied,

    /// <summary>
    /// An admin dismissed the proposal; the track is not looked up again.
    /// </summary>
    Dismissed,
}
