namespace WaveMP.Data.Repositories;

/// <summary>
/// What an import of a library file takes over for a track; <c>null</c> leaves the value as it is.
/// </summary>
/// <param name="TrackId">Id of the track.</param>
/// <param name="Rating">The rating in stars (1 to 5) for a track the profile has not rated yet.</param>
/// <param name="PlayCount">How often the profile played the track in the other player: the plays an earlier import
/// took over are replaced by this many plays; 0 removes them.</param>
/// <param name="LastPlayedAt">When the track was played for the last time, the time of every play taken over;
/// needed for a <paramref name="PlayCount"/> above 0.</param>
/// <param name="AddedAt">When the track was added to the other library: the date added of the track if it is
/// earlier.</param>
public sealed record ImportedTrackValues(
    Guid TrackId,
    int? Rating = null,
    int? PlayCount = null,
    DateTimeOffset? LastPlayedAt = null,
    DateTimeOffset? AddedAt = null);
