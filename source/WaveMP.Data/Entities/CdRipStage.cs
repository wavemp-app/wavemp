namespace WaveMP.Data.Entities;

/// <summary>
/// The step a ripped CD is at while it is processed. Stored as its name.
/// </summary>
public enum CdRipStage
{
    /// <summary>
    /// The disc is looked up at MusicBrainz and the front cover of its release is fetched.
    /// </summary>
    LookingUp,

    /// <summary>
    /// The tracks are encoded to FLAC, tagged and handed to the import pipeline.
    /// </summary>
    Encoding,
}
