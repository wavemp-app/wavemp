namespace WaveMP.Core.Merging.Merges;

/// <summary>
/// What kind of merge the server sees in the songs.
/// </summary>
public enum TrackMergeKind
{
    /// <summary>
    /// One song brings the audio file, another one the video: the merged song has both, nothing goes into the trash
    /// but pictures or lyrics whose name is taken.
    /// </summary>
    AudioAndVideo,

    /// <summary>
    /// Several songs bring files of the same kind: the merged song keeps the best of each kind, the others go into the
    /// trash.
    /// </summary>
    SameKind,
}
