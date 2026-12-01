namespace WaveMP.Data.Entities;

/// <summary>
/// A skip of a track by a user: the user moved on to another song before the play counted for the history (see
/// <see cref="PlayHistoryEntry"/>). The radio ranks songs the user often skips lower. The entry disappears with its
/// user and with its track; a track a rescan finds at a new place keeps its id and so its skips. Skips are private to
/// the user and never shown.
/// </summary>
public class TrackSkip
{
    public Guid Id { get; set; }

    public required Guid UserId { get; set; }

    public User? User { get; set; }

    public required Guid TrackId { get; set; }

    public Track? Track { get; set; }

    /// <summary>
    /// When the user skipped the track.
    /// </summary>
    public required DateTimeOffset SkippedAt { get; set; }
}
