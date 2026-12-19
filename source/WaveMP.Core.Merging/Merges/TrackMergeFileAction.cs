namespace WaveMP.Core.Merging.Merges;

/// <summary>
/// What a merge does with a file of the songs.
/// </summary>
public enum TrackMergeFileAction
{
    /// <summary>
    /// The file stays where it is; it is a file of the merged song already.
    /// </summary>
    Keep,

    /// <summary>
    /// The file gets the folder and base name of the merged song and keeps its extension.
    /// </summary>
    Move,

    /// <summary>
    /// The file goes into the trash: an audio file or video of lower quality, or a picture or lyrics file whose name
    /// the merged song has already.
    /// </summary>
    Trash,
}
