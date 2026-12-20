namespace WaveMP.Data.Entities;

/// <summary>
/// The kind of file the admin selects for a track. Stored as its name. The cover of a track is never selected: it
/// follows the fixed rule of the covers (a picture file with the base name of the track, otherwise its embedded
/// picture).
/// </summary>
public enum FileSelectionCategory
{
    /// <summary>
    /// The audio file the track plays.
    /// </summary>
    Audio,

    /// <summary>
    /// The video file the track plays.
    /// </summary>
    Video,
}
