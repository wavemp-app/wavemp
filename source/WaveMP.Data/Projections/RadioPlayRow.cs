namespace WaveMP.Data.Projections;

/// <summary>
/// A play of the history of a user, as the radio reads it.
/// </summary>
/// <param name="TrackId">Id of the track.</param>
/// <param name="PlayedAt">When the play started.</param>
public sealed record RadioPlayRow(Guid TrackId, DateTimeOffset PlayedAt);
