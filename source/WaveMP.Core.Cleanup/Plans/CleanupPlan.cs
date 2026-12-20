using WaveMP.Core.Cleanup.Categories;

namespace WaveMP.Core.Cleanup.Plans;

/// <summary>
/// What the clean-up found, per category, at one moment.
/// </summary>
/// <param name="Items">The files of each category that was looked at, each list ordered by media folder and path.
/// </param>
/// <param name="CheckedAt">When the folders were looked at.</param>
public sealed record CleanupPlan(
    IReadOnlyDictionary<CleanupCategory, IReadOnlyList<CleanupItem>> Items,
    DateTimeOffset CheckedAt)
{
    /// <summary>
    /// The files of a category; empty for a category that was not looked at.
    /// </summary>
    public IReadOnlyList<CleanupItem> Of(CleanupCategory category)
    {
        return Items.TryGetValue(category, out IReadOnlyList<CleanupItem>? items) ? items : [];
    }
}
