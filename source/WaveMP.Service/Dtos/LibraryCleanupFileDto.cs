namespace WaveMP.Service.Dtos;

/// <summary>
/// A file or an empty folder that the clean-up of the library would remove.
/// </summary>
public sealed class LibraryCleanupFileDto
{
    /// <summary>
    /// Path relative to its media folder, or for files of the data folder and the cache relative to the data folder
    /// (e.g. <c>lyrics/replaced/…/Song.lrc</c>), with <c>/</c> as separator.
    /// </summary>
    public required string Path { get; init; }

    /// <summary>
    /// The media source of a file of a media folder; null for the data folder and the cache.
    /// </summary>
    public required Guid? SourceId { get; init; }

    /// <summary>
    /// Name of the media source; null for the data folder and the cache.
    /// </summary>
    public required string? SourceName { get; init; }

    /// <summary>
    /// Size in bytes; 0 for a folder.
    /// </summary>
    public required long SizeBytes { get; init; }

    /// <summary>
    /// Time of the last change, or of the last use of a file of the cache.
    /// </summary>
    public required DateTimeOffset? ModifiedAt { get; init; }

    /// <summary>
    /// How the file goes.
    /// </summary>
    public required LibraryCleanupRemovalDto Removal { get; init; }
}
