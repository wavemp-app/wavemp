namespace WaveMP.Data.Entities;

/// <summary>
/// What a radio in the player starts from.
/// </summary>
public enum PlaybackRadioKind
{
    /// <summary>
    /// The personal radio of the user; it has no seed.
    /// </summary>
    Personal,

    Genre,
    Mood,
    Artist,
    Album,
    Track,
}
