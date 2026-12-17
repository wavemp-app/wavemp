namespace WaveMP.Core.Trash.Services;

/// <summary>
/// What restoring a file from the trash did.
/// </summary>
public enum TrashRestoreStatus
{
    /// <summary>
    /// The file is back at its original path; the next scan finds it.
    /// </summary>
    Restored,

    /// <summary>
    /// There is no file in the trash with the id.
    /// </summary>
    NotFound,

    /// <summary>
    /// The media source of the file no longer exists or its folder is not there.
    /// </summary>
    SourceUnavailable,

    /// <summary>
    /// The file is no longer in the trash folder.
    /// </summary>
    FileMissing,

    /// <summary>
    /// Another file is at the original path; nothing was changed.
    /// </summary>
    TargetExists,

    /// <summary>
    /// The media folder cannot be written; nothing was changed.
    /// </summary>
    NotWritable,
}
