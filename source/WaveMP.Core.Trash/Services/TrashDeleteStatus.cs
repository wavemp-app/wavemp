namespace WaveMP.Core.Trash.Services;

/// <summary>
/// What deleting a file from the trash for good did.
/// </summary>
public enum TrashDeleteStatus
{
    /// <summary>
    /// The file and its entry are gone (also if the file had already disappeared from the trash folder).
    /// </summary>
    Deleted,

    /// <summary>
    /// There is no file in the trash with the id.
    /// </summary>
    NotFound,

    /// <summary>
    /// The media source of the file no longer exists or its folder is not there; the file stays.
    /// </summary>
    SourceUnavailable,

    /// <summary>
    /// The file cannot be deleted; it stays.
    /// </summary>
    NotWritable,
}
