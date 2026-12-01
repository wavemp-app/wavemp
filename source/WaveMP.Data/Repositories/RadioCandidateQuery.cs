namespace WaveMP.Data.Repositories;

/// <summary>
/// The tracks the radio may choose for a user. Tracks with the thumbs down of the user and the excluded tracks are never
/// part of it; every given filter must match.
/// </summary>
/// <param name="UserId">Id of the user, whose ratings and favorites count.</param>
/// <param name="Limit">Maximum number of tracks; a random selection if there are more.</param>
/// <param name="IncludeVideoOnly">Whether tracks that only have a music video are candidates.</param>
/// <param name="ExcludedTrackIds">Tracks that are never candidates.</param>
/// <param name="GenreId">Only tracks of this genre.</param>
/// <param name="MoodId">Only tracks of this mood.</param>
/// <param name="ArtistIds">Only tracks with one of these artists.</param>
/// <param name="GenreIds">Only tracks of one of these genres.</param>
/// <param name="TrackIds">Only these tracks.</param>
/// <param name="PlayedOnly">Only tracks the user played, the most played first instead of a random selection.</param>
public sealed record RadioCandidateQuery(
    Guid UserId,
    int Limit,
    bool IncludeVideoOnly,
    IReadOnlyCollection<Guid> ExcludedTrackIds,
    Guid? GenreId = null,
    Guid? MoodId = null,
    IReadOnlyCollection<Guid>? ArtistIds = null,
    IReadOnlyCollection<Guid>? GenreIds = null,
    IReadOnlyCollection<Guid>? TrackIds = null,
    bool PlayedOnly = false);
