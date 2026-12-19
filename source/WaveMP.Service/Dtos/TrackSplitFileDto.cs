namespace WaveMP.Service.Dtos;

/// <summary>
/// A file of a song that is split.
/// </summary>
public sealed class TrackSplitFileDto
{
    /// <summary>
    /// Id of the file, as ListTrackFiles gives it.
    /// </summary>
    public required Guid Id { get; init; }

    /// <summary>
    /// Category of the file.
    /// </summary>
    public required MediaFileKindDto Kind { get; init; }

    /// <summary>
    /// Its path relative to the folder of the media source, with <c>/</c>.
    /// </summary>
    public required string RelativePath { get; init; }

    /// <summary>
    /// Whether it becomes a file of the new song.
    /// </summary>
    public required bool MovesToNewTrack { get; init; }

    /// <summary>
    /// Its path after the split: the new one for a file of the new song, otherwise the same.
    /// </summary>
    public required string NewRelativePath { get; init; }

    /// <summary>
    /// Size in bytes, as the last scan saw it.
    /// </summary>
    public required long SizeBytes { get; init; }
}
