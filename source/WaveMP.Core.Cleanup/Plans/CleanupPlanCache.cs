namespace WaveMP.Core.Cleanup.Plans;

/// <summary>
/// The plan of the last overview, so the pages of its categories show the same files without walking the folders for
/// every page. One for the whole service.
/// </summary>
internal sealed class CleanupPlanCache
{
    private readonly Lock _lock = new();
    private CleanupPlan? _plan;

    /// <summary>
    /// The last plan, if it was made after <paramref name="notBefore"/>.
    /// </summary>
    public CleanupPlan? Find(DateTimeOffset notBefore)
    {
        lock (_lock)
        {
            return _plan is { } plan && plan.CheckedAt >= notBefore ? plan : null;
        }
    }

    public void Keep(CleanupPlan plan)
    {
        lock (_lock)
        {
            _plan = plan;
        }
    }

    /// <summary>
    /// Forgets the plan, e.g. after files were removed.
    /// </summary>
    public void Forget()
    {
        lock (_lock)
        {
            _plan = null;
        }
    }
}
