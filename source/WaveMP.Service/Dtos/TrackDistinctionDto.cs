namespace WaveMP.Service.Dtos;

/// <summary>
/// A song marked as "not the same song" as another one: the duplicate suggestions never propose to merge the two
/// until the admin takes it back (UnmarkTracksDistinct).
/// </summary>
public sealed class TrackDistinctionDto
{
    /// <summary>
    /// Id of the other song.
    /// </summary>
    public required Guid TrackId { get; init; }

    /// <summary>
    /// Its title.
    /// </summary>
    public required string Title { get; init; }

    /// <summary>
    /// Name of its first artist; null if unknown.
    /// </summary>
    public string? ArtistName { get; init; }

    /// <summary>
    /// Title of its album; null without album.
    /// </summary>
    public string? AlbumTitle { get; init; }

    /// <summary>
    /// Its duration in milliseconds; null if unknown.
    /// </summary>
    public long? DurationMilliseconds { get; init; }

    /// <summary>
    /// Whether it has an audio file.
    /// </summary>
    public required bool HasAudio { get; init; }

    /// <summary>
    /// Whether it has a video.
    /// </summary>
    public required bool HasVideo { get; init; }

    /// <summary>
    /// How the two songs were marked.
    /// </summary>
    public required TrackDistinctionOriginDto Origin { get; init; }

    /// <summary>
    /// When they were marked.
    /// </summary>
    public required DateTimeOffset MarkedAt { get; init; }
}
