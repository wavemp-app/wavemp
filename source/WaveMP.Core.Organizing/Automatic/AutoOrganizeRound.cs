namespace WaveMP.Core.Organizing.Automatic;

/// <summary>
/// What one round of automatic organizing did.
/// </summary>
/// <param name="NextRunAt">When the next round should run: at once if more songs are due, when the next song is due,
/// or after the retry interval if songs wait; <c>null</c> if nothing is queued or automatic organizing is off.</param>
/// <param name="Moved">Songs whose files moved.</param>
/// <param name="Unchanged">Songs that were in place already.</param>
/// <param name="Conflicts">Songs whose move has a conflict; they stay where they are.</param>
/// <param name="Waiting">Songs that wait, e.g. because they play.</param>
public sealed record AutoOrganizeRound(
    DateTimeOffset? NextRunAt,
    int Moved,
    int Unchanged,
    int Conflicts,
    int Waiting)
{
    public static AutoOrganizeRound Idle(DateTimeOffset? nextRunAt)
    {
        return new AutoOrganizeRound(nextRunAt, 0, 0, 0, 0);
    }
}
