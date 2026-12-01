namespace WaveMP.Data.Repositories;

/// <summary>
/// Random tracks for the Subsonic API, chosen by the rules of every random selection of the user (see
/// <see cref="Queries.RandomSelection"/>).
/// </summary>
/// <param name="UserId">The user the tracks are chosen for: never a track with the thumbs down of the user, tracks with
/// more stars more often.</param>
/// <param name="Size">Maximum number of tracks.</param>
/// <param name="Genre">Only tracks of this genre, without regard to case.</param>
/// <param name="FromYear">Only tracks of this year or later.</param>
/// <param name="ToYear">Only tracks of this year or earlier.</param>
/// <param name="SourceId">Only tracks of this media source.</param>
public sealed record SubsonicRandomTrackQuery(
    Guid UserId,
    int Size,
    string? Genre = null,
    int? FromYear = null,
    int? ToYear = null,
    Guid? SourceId = null);
