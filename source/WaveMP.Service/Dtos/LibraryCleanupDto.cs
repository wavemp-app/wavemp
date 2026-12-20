namespace WaveMP.Service.Dtos;

/// <summary>
/// What the clean-up of the library found: every category with the number and size of its files.
/// </summary>
public sealed class LibraryCleanupDto
{
    /// <summary>
    /// All categories, also those without files, in the order the clean-up lists them.
    /// </summary>
    public required IReadOnlyList<LibraryCleanupCategorySummaryDto> Categories { get; init; }

    /// <summary>
    /// Number of the files of all categories.
    /// </summary>
    public required int FileCount { get; init; }

    /// <summary>
    /// Size of the files of all categories together in bytes.
    /// </summary>
    public required long TotalSizeBytes { get; init; }

    /// <summary>
    /// When the folders were looked at.
    /// </summary>
    public required DateTimeOffset CheckedAt { get; init; }
}
