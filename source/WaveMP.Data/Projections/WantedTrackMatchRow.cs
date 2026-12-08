namespace WaveMP.Data.Projections;

/// <summary>
/// A possible match of a wanted song in the library that the admin has not decided on yet.
/// </summary>
/// <param name="WantedTrackId">Id of the wanted song.</param>
/// <param name="TrackId">Id of the similar track of the library.</param>
/// <param name="Score">How similar the two are, from 0 to 100.</param>
/// <param name="FoundAt">When the match was found.</param>
public sealed record WantedTrackMatchRow(Guid WantedTrackId, Guid TrackId, int Score, DateTimeOffset FoundAt);
