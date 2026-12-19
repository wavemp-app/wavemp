namespace WaveMP.Service.Dtos;

/// <summary>
/// A file of a merge with what happens to it.
/// </summary>
public sealed class TrackMergeFileDto
{
    /// <summary>
    /// Id of the file, as ListTrackFiles gives it.
    /// </summary>
    public required Guid Id { get; init; }

    /// <summary>
    /// Id of the song the file belongs to before the merge.
    /// </summary>
    public required Guid TrackId { get; init; }

    /// <summary>
    /// Category of the file.
    /// </summary>
    public required MediaFileKindDto Kind { get; init; }

    /// <summary>
    /// Its path relative to the folder of the media source, with <c>/</c>.
    /// </summary>
    public required string RelativePath { get; init; }

    /// <summary>
    /// Its path after the merge; null for a file that goes into the trash.
    /// </summary>
    public string? NewRelativePath { get; init; }

    /// <summary>
    /// What happens to the file.
    /// </summary>
    public required TrackMergeFileActionDto Action { get; init; }

    /// <summary>
    /// Size in bytes, as the last scan saw it.
    /// </summary>
    public required long SizeBytes { get; init; }

    /// <summary>
    /// Bitrate in bit/s; null if unknown.
    /// </summary>
    public int? Bitrate { get; init; }

    /// <summary>
    /// Duration in milliseconds of an audio file or video; null if unknown.
    /// </summary>
    public long? DurationMilliseconds { get; init; }

    /// <summary>
    /// Width of a video or picture in pixels; null otherwise.
    /// </summary>
    public int? Width { get; init; }

    /// <summary>
    /// Height of a video or picture in pixels; null otherwise.
    /// </summary>
    public int? Height { get; init; }

    /// <summary>
    /// How many of the checked tags (title, artist, album, year, track number, genre) the file has.
    /// </summary>
    public required int TagCount { get; init; }
}
