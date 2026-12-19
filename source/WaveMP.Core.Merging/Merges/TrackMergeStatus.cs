namespace WaveMP.Core.Merging.Merges;

/// <summary>
/// The outcome of a merge or its preview. Except for <see cref="Done"/>, nothing was changed.
/// </summary>
public enum TrackMergeStatus
{
    Done,

    /// <summary>
    /// Fewer than two different songs, or more than <see cref="TrackMergePlans.MaxSongs"/>.
    /// </summary>
    Invalid,

    /// <summary>
    /// One of the songs does not exist.
    /// </summary>
    TrackNotFound,

    /// <summary>
    /// The chosen audio file or video is no audio file or video of the songs.
    /// </summary>
    FileNotFound,

    /// <summary>
    /// The songs lie in different media sources; files are never moved from one media folder into another.
    /// </summary>
    SourcesDiffer,

    /// <summary>
    /// The media folder of the songs is not available.
    /// </summary>
    SourceUnavailable,

    /// <summary>
    /// A file of the media folder that is not part of the merge has the name a file of the merge would get.
    /// </summary>
    NameTaken,

    /// <summary>
    /// A file could not be moved or put into the trash, e.g. in a media folder mounted read-only.
    /// </summary>
    NotMovable,
}
