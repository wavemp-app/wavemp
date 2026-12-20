using WaveMP.Core.Cleanup.Categories;

namespace WaveMP.Core.Cleanup.Plans;

/// <summary>
/// A file or an empty folder that the clean-up would remove.
/// </summary>
/// <param name="Category">The category of the file.</param>
/// <param name="Removal">How the file goes.</param>
/// <param name="SourceId">The media source of a file of a media folder; <c>null</c> for the data folder.</param>
/// <param name="SourceName">The name of that media source.</param>
/// <param name="Path">Path of the file relative to its media folder, or relative to the data folder (e.g.
/// <c>lyrics/replaced/…/Song.lrc</c>), separated by <c>/</c>.</param>
/// <param name="Size">Size in bytes; 0 for a folder.</param>
/// <param name="ModifiedAt">Time of the last change of the file, or the last use of a file of the cache.</param>
public sealed record CleanupItem(
    CleanupCategory Category,
    CleanupRemoval Removal,
    Guid? SourceId,
    string? SourceName,
    string Path,
    long Size,
    DateTimeOffset? ModifiedAt)
{
    /// <summary>
    /// Absolute path of the file or folder on the disk; empty for a file of the cache.
    /// </summary>
    internal string FullPath { get; init; } = string.Empty;

    /// <summary>
    /// The entry of a copy of a replaced picture or of replaced lyrics, removed together with the copy.
    /// </summary>
    internal Guid? EntryId { get; init; }
}
