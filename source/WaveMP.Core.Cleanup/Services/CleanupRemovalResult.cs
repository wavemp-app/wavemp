using WaveMP.Core.Cleanup.Categories;

namespace WaveMP.Core.Cleanup.Services;

/// <summary>
/// What a removal of the clean-up did.
/// </summary>
public enum CleanupRemovalStatus
{
    /// <summary>
    /// The files of the categories were removed; files that could not be removed are counted.
    /// </summary>
    Done,

    /// <summary>
    /// A scan or an organize run works on the media folders; nothing was removed.
    /// </summary>
    Busy,
}

/// <summary>
/// What a removal did in one category.
/// </summary>
/// <param name="Category">The category.</param>
/// <param name="RemovedCount">Files (or empty folders) that were removed.</param>
/// <param name="RemovedSize">Size of the removed files together in bytes.</param>
/// <param name="FailedCount">Files that stayed, e.g. because they cannot be written or a folder is no longer empty.
/// </param>
public sealed record CleanupCategoryResult(
    CleanupCategory Category,
    int RemovedCount,
    long RemovedSize,
    int FailedCount);

/// <summary>
/// The outcome of a removal of the clean-up: per selected category in the order of the clean-up.
/// </summary>
public sealed record CleanupRemovalResult(CleanupRemovalStatus Status, IReadOnlyList<CleanupCategoryResult> Categories)
{
    public int RemovedCount => Categories.Sum(category => category.RemovedCount);

    public long RemovedSize => Categories.Sum(category => category.RemovedSize);

    public int FailedCount => Categories.Sum(category => category.FailedCount);
}
