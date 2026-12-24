namespace WaveMP.Data.Projections;

/// <summary>
/// What a profile and the library know of a track before an import of a library file changes it.
/// </summary>
/// <param name="TrackId">Id of the track.</param>
/// <param name="FirstSeenAt">When the library found the track for the first time (its date added).</param>
/// <param name="Rating">The rating of the profile in stars; <c>null</c> without rating.</param>
/// <param name="ImportedPlays">Number of plays of the profile an earlier import of a library file took over.</param>
public sealed record ImportedTrackStateRow(Guid TrackId, DateTimeOffset FirstSeenAt, int? Rating, int ImportedPlays);
