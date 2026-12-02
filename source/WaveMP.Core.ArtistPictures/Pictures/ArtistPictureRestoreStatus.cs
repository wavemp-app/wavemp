namespace WaveMP.Core.ArtistPictures.Pictures;

/// <summary>
/// What happened when an earlier picture of an artist was restored.
/// </summary>
public enum ArtistPictureRestoreStatus
{
    /// <summary>
    /// The earlier picture lies in the folder of the artist again and the library shows it.
    /// </summary>
    Restored,

    /// <summary>
    /// The artist does not exist (any more).
    /// </summary>
    ArtistNotFound,

    /// <summary>
    /// The earlier picture does not exist for the artist, or its copy is gone.
    /// </summary>
    VersionNotFound,

    /// <summary>
    /// The copy of the earlier picture is damaged; it is not restored.
    /// </summary>
    VersionDamaged,

    /// <summary>
    /// A picture in the folder of the artist could not be copied into the data folder and checked; nothing changed.
    /// </summary>
    BackupFailed,

    /// <summary>
    /// The folder of the artist is gone or cannot be written, or the library does not read the format; nothing
    /// changed.
    /// </summary>
    Unavailable,
}
