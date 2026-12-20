using WaveMP.Core.Cleanup.Categories;

namespace WaveMP.Core.Cleanup.Plans;

/// <summary>
/// One category of the clean-up: how many files it would remove and how large they are together.
/// </summary>
/// <param name="Category">The category.</param>
/// <param name="FileCount">Number of the files (or empty folders).</param>
/// <param name="TotalSize">Size of the files together in bytes.</param>
/// <param name="IsPreselected">Whether the category is selected by default.</param>
/// <param name="Removals">How its files go.</param>
public sealed record CleanupCategorySummary(
    CleanupCategory Category,
    int FileCount,
    long TotalSize,
    bool IsPreselected,
    IReadOnlyList<CleanupRemoval> Removals);

/// <summary>
/// All categories of the clean-up with their numbers, in the order of <see cref="CleanupCategories.All"/>.
/// </summary>
/// <param name="Categories">The categories.</param>
/// <param name="CheckedAt">When the folders were looked at.</param>
public sealed record CleanupOverview(IReadOnlyList<CleanupCategorySummary> Categories, DateTimeOffset CheckedAt)
{
    /// <summary>
    /// Number of the files of all categories.
    /// </summary>
    public int FileCount => Categories.Sum(category => category.FileCount);

    /// <summary>
    /// Size of the files of all categories in bytes.
    /// </summary>
    public long TotalSize => Categories.Sum(category => category.TotalSize);

    /// <summary>
    /// The overview of a plan that looked at all categories.
    /// </summary>
    public static CleanupOverview Of(CleanupPlan plan)
    {
        return new CleanupOverview(
            [.. CleanupCategories.All.Select(category =>
            {
                IReadOnlyList<CleanupItem> items = plan.Of(category);
                return new CleanupCategorySummary(
                    category,
                    items.Count,
                    items.Sum(item => item.Size),
                    CleanupCategories.IsPreselected(category),
                    CleanupCategories.RemovalsOf(category));
            })],
            plan.CheckedAt);
    }
}
