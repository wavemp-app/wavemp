namespace WaveMP.Service.Dtos;

/// <summary>
/// A possible duplicate of a song: another song of the same media folder with the same artist and title (compared
/// normalized) whose duration differs by a few seconds at most.
/// </summary>
public sealed class TrackDuplicateDto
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
    /// Its folder relative to the folder of the media source, with <c>/</c>.
    /// </summary>
    public required string DirectoryPath { get; init; }

    /// <summary>
    /// Its file name without extension.
    /// </summary>
    public required string BaseName { get; init; }

    /// <summary>
    /// The kind of merge the two songs would make.
    /// </summary>
    public required TrackMergeKindDto MergeKind { get; init; }
}
