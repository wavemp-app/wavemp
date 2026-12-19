namespace WaveMP.Core.Trash.Deletions;

/// <summary>
/// The outcome of a deletion or its preview. Except for <see cref="Done"/>, nothing was changed.
/// </summary>
public enum TrackDeletionStatus
{
    /// <summary>
    /// The preview is ready, or the files are in the trash.
    /// </summary>
    Done,

    /// <summary>
    /// The song does not exist.
    /// </summary>
    TrackNotFound,

    /// <summary>
    /// One of the files is no file of the song.
    /// </summary>
    FileNotFound,

    /// <summary>
    /// The media source of the song is unknown or its folder is not there, e.g. a disk that is not mounted.
    /// </summary>
    SourceUnavailable,

    /// <summary>
    /// A file could not be moved into the trash, e.g. a media folder mounted read-only.
    /// </summary>
    Failed,
}
