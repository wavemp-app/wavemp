namespace WaveMP.Data.Projections;

/// <summary>
/// A song of the library with the values a wanted song is compared with.
/// </summary>
/// <param name="TrackId">Id of the track.</param>
/// <param name="Title">Title of the track.</param>
/// <param name="Artists">Names of the artists of the track in their order.</param>
/// <param name="Album">Title of its album; <c>null</c> without album.</param>
/// <param name="Duration">Duration of the track.</param>
/// <param name="HasAudio">Whether the track has an audio file.</param>
public sealed record LibrarySongRow(
    Guid TrackId,
    string Title,
    IReadOnlyList<string> Artists,
    string? Album,
    TimeSpan? Duration,
    bool HasAudio);
