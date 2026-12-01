namespace WaveMP.Data.Projections;

/// <summary>
/// A track with what the radio weighs for a user: what it is like and what the user thinks of it.
/// </summary>
/// <param name="TrackId">Id of the track.</param>
/// <param name="ArtistIds">Ids of all artists of the track in their order; empty if unknown.</param>
/// <param name="AlbumId">Id of the album; <c>null</c> if unknown.</param>
/// <param name="GenreId">Id of the genre; <c>null</c> if unknown.</param>
/// <param name="MoodId">Id of the mood; <c>null</c> if unknown.</param>
/// <param name="Year">Year of the track; <c>null</c> if unknown.</param>
/// <param name="HasAudio">Whether the track has an audio file; <c>false</c> for songs with a music video only.</param>
/// <param name="IsFavorite">Whether the user marked the track as favorite.</param>
/// <param name="Rating">Rating of the user, 1 to 5 stars; 0 if the user did not rate the track.</param>
/// <param name="IsDisliked">Whether the user gave the track the thumbs down. Candidates of the radio never have
/// it.</param>
public sealed record RadioTrackRow(
    Guid TrackId,
    IReadOnlyList<Guid> ArtistIds,
    Guid? AlbumId,
    Guid? GenreId,
    Guid? MoodId,
    int? Year,
    bool HasAudio,
    bool IsFavorite,
    int Rating,
    bool IsDisliked = false);
