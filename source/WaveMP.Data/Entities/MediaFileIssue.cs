namespace WaveMP.Data.Entities;

/// <summary>
/// A problem found while reading a media file. The file stays in the library. Stored as its name.
/// </summary>
public enum MediaFileIssue
{
    /// <summary>
    /// The tags cannot be read; ffprobe could read the file.
    /// </summary>
    TagsUnreadable,

    /// <summary>
    /// ffprobe cannot read the file; its tags could be read.
    /// </summary>
    ProbeFailed,

    /// <summary>
    /// The file cannot be read at all, or not a single frame of its sound or picture can be decoded.
    /// </summary>
    Unreadable,

    /// <summary>
    /// The sound or picture of the file is protected by a copy protection (DRM), so it cannot be played. A song never
    /// plays such a file, and a file without another audio or video file of its base name forms no song.
    /// </summary>
    Protected,
}
