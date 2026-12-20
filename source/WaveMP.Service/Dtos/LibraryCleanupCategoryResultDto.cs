namespace WaveMP.Service.Dtos;

/// <summary>
/// What a removal of the clean-up did in one category.
/// </summary>
public sealed class LibraryCleanupCategoryResultDto
{
    public required LibraryCleanupCategoryDto Category { get; init; }

    /// <summary>
    /// Files (or empty folders) removed.
    /// </summary>
    public required int RemovedCount { get; init; }

    /// <summary>
    /// Size of the removed files together in bytes.
    /// </summary>
    public required long RemovedSizeBytes { get; init; }

    /// <summary>
    /// Files that stayed, e.g. because they cannot be written or a folder is no longer empty.
    /// </summary>
    public required int FailedCount { get; init; }
}
