namespace WaveMP.Core.Cleanup.Categories;

/// <summary>
/// How the clean-up removes a file.
/// </summary>
public enum CleanupRemoval
{
    /// <summary>
    /// A file of a media folder goes into the trash of its media folder, where it can be restored.
    /// </summary>
    Trash,

    /// <summary>
    /// A file of the data folder or an empty folder is deleted for good.
    /// </summary>
    Delete,

    /// <summary>
    /// The cache is cleared.
    /// </summary>
    Clear,
}
