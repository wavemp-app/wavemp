using WaveMP.Data.Entities;

namespace WaveMP.Data.Repositories;

/// <summary>
/// A song as the duplicate suggestions and the list of songs marked as "not the same song" show it.
/// </summary>
/// <param name="TrackId">Id of the song.</param>
/// <param name="Title">Its title.</param>
/// <param name="ArtistName">Name of its first artist; <c>null</c> if unknown.</param>
/// <param name="AlbumTitle">Title of its album; <c>null</c> without album.</param>
/// <param name="Duration">Its duration; <c>null</c> if unknown.</param>
/// <param name="HasAudio">Whether it has an audio file.</param>
/// <param name="HasVideo">Whether it has a video.</param>
/// <param name="DirectoryPath">Its folder relative to the folder of its source.</param>
/// <param name="BaseName">Its base name.</param>
/// <param name="Origin">How the two songs were marked as "not the same song"; <c>null</c> for a suggestion.</param>
/// <param name="MarkedAt">When they were marked; <c>null</c> for a suggestion.</param>
public sealed record TrackDuplicateRow(
    Guid TrackId,
    string Title,
    string? ArtistName,
    string? AlbumTitle,
    TimeSpan? Duration,
    bool HasAudio,
    bool HasVideo,
    string DirectoryPath,
    string BaseName,
    TrackDistinctionOrigin? Origin = null,
    DateTimeOffset? MarkedAt = null);
