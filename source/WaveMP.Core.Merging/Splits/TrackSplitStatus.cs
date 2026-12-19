namespace WaveMP.Core.Merging.Splits;

/// <summary>
/// The outcome of a split or its preview. Except for <see cref="Done"/>, nothing was changed.
/// </summary>
public enum TrackSplitStatus
{
    Done,

    /// <summary>
    /// The song does not exist.
    /// </summary>
    TrackNotFound,

    /// <summary>
    /// A chosen file is no file of the song.
    /// </summary>
    FileNotFound,

    /// <summary>
    /// The chosen files have no audio file and no video, or they are all audio files and videos of the song: each of
    /// the two songs needs one.
    /// </summary>
    NeedsMedia,

    /// <summary>
    /// The base name is empty, the one of the song, or no valid file name (see
    /// <see cref="Organizing.Templates.PathNameSanitizer"/>), or the paths would be too long.
    /// </summary>
    InvalidName,

    /// <summary>
    /// A file or song of the folder has the base name already.
    /// </summary>
    NameTaken,

    /// <summary>
    /// The media folder of the song is not available.
    /// </summary>
    SourceUnavailable,

    /// <summary>
    /// A file could not be renamed, e.g. in a media folder mounted read-only.
    /// </summary>
    NotMovable,
}
