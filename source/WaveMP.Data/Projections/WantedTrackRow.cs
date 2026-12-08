namespace WaveMP.Data.Projections;

/// <summary>
/// A wanted song without file, as it was imported.
/// </summary>
/// <param name="Id">Id of the wanted song.</param>
/// <param name="Title">Title as imported.</param>
/// <param name="Artist">Artists as imported, as one text; <c>null</c> if unknown.</param>
/// <param name="Album">Album as imported; <c>null</c> if unknown.</param>
/// <param name="Duration">Duration as imported; <c>null</c> if unknown.</param>
/// <param name="CreatedAt">When the song was wanted for the first time.</param>
/// <param name="DeclinedAt">When the admin marked it as "will not be added"; <c>null</c> while it is wanted.</param>
public sealed record WantedTrackRow(
    Guid Id,
    string Title,
    string? Artist,
    string? Album,
    TimeSpan? Duration,
    DateTimeOffset CreatedAt,
    DateTimeOffset? DeclinedAt);
