namespace WaveMP.Core.Radio.Stations;

/// <summary>
/// What a radio starts from.
/// </summary>
public enum RadioStationKind
{
    /// <summary>
    /// The personal radio of the profile: music like the music the profile listens to.
    /// </summary>
    Personal,

    /// <summary>
    /// Songs of one genre, those the profile likes first.
    /// </summary>
    Genre,

    /// <summary>
    /// Songs of one mood, those the profile likes first.
    /// </summary>
    Mood,

    /// <summary>
    /// Songs of an artist and of similar artists.
    /// </summary>
    Artist,

    /// <summary>
    /// Songs like those of an album; the album itself does not play.
    /// </summary>
    Album,

    /// <summary>
    /// Songs like one song.
    /// </summary>
    Track,
}
