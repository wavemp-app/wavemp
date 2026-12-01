namespace WaveMP.Data.Projections;

/// <summary>
/// A track autoplay may choose, with what the choice weighs for the user.
/// </summary>
/// <param name="TrackId">Id of the track.</param>
/// <param name="ArtistIds">Ids of all artists of the track in their order; empty if unknown.</param>
/// <param name="Genre">Genre of the track; <c>null</c> if unknown.</param>
/// <param name="Year">Year of the track; <c>null</c> if unknown.</param>
/// <param name="HasAudio">Whether the track has an audio file; <c>false</c> for songs with a music video only.</param>
/// <param name="IsFavorite">Whether the user marked the track as favorite.</param>
/// <param name="Rating">Rating of the user, 1 to 5 stars; 0 if the user did not rate the track. Tracks with the thumbs
/// down of the user are never candidates.</param>
public sealed record AutoplayCandidateRow(
    Guid TrackId,
    IReadOnlyList<Guid> ArtistIds,
    string? Genre,
    int? Year,
    bool HasAudio,
    bool IsFavorite,
    int Rating);
