namespace WaveMP.Data.Entities;

/// <summary>
/// A song waiting in the queue of automatic organizing: its files are moved to the place the layout template gives
/// them once the delay after its last change is over and nothing plays, streams or transcodes it. The queue lives in
/// the database, so it survives restarts; one entry per song, a new change only moves its time on. Removed once the
/// song was moved (or is in place already), when its move has a conflict (then the song is listed by the library
/// check), when an admin clears the queue and with the song.
/// </summary>
public class AutoOrganizeEntry
{
    public required Guid TrackId { get; set; }

    public Track? Track { get; set; }

    /// <summary>
    /// The last change that queued the song.
    /// </summary>
    public required AutoOrganizeTrigger Trigger { get; set; }

    /// <summary>
    /// When the song was queued first.
    /// </summary>
    public required DateTimeOffset QueuedAt { get; set; }

    /// <summary>
    /// When the song was queued last; an entry changed after its move was planned stays for another move.
    /// </summary>
    public required DateTimeOffset ChangedAt { get; set; }

    /// <summary>
    /// The song is not moved before this time: the delay after its last change, so several edits in a row lead to one
    /// move.
    /// </summary>
    public required DateTimeOffset DueAt { get; set; }

    /// <summary>
    /// Why the last attempt did not move the song; <c>null</c> before the first attempt.
    /// </summary>
    public AutoOrganizeWaitReason? WaitReason { get; set; }

    /// <summary>
    /// When the song was last tried.
    /// </summary>
    public DateTimeOffset? CheckedAt { get; set; }
}
