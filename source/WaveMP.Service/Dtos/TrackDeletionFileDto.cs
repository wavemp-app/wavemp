namespace WaveMP.Service.Dtos;

/// <summary>
/// A file of a track that goes into the trash.
/// </summary>
public sealed class TrackDeletionFileDto
{
    /// <summary>
    /// Id of the file, as ListTrackFiles gives it.
    /// </summary>
    public required Guid Id { get; init; }

    /// <summary>
    /// Path relative to the folder of the media source, with <c>/</c>.
    /// </summary>
    public required string RelativePath { get; init; }

    /// <summary>
    /// Category of the file.
    /// </summary>
    public required MediaFileKindDto Kind { get; init; }

    /// <summary>
    /// Size in bytes, as the last scan saw it.
    /// </summary>
    public required long SizeBytes { get; init; }
}
