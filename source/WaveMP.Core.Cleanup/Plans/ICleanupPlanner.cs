using WaveMP.Core.Cleanup.Categories;

namespace WaveMP.Core.Cleanup.Plans;

/// <summary>
/// Looks at the media folders, the data folder and the cache and lists what the clean-up would remove. Changes
/// nothing.
/// </summary>
internal interface ICleanupPlanner
{
    /// <summary>
    /// The files of the categories (all of them for <c>null</c>).
    /// </summary>
    Task<CleanupPlan> PlanAsync(
        IReadOnlySet<CleanupCategory>? categories,
        CancellationToken cancellationToken = default);
}
