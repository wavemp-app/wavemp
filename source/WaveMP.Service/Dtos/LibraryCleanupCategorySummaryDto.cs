namespace WaveMP.Service.Dtos;

/// <summary>
/// One category of the clean-up of the library.
/// </summary>
public sealed class LibraryCleanupCategorySummaryDto
{
    public required LibraryCleanupCategoryDto Category { get; init; }

    /// <summary>
    /// Number of the files (or empty folders) of the category.
    /// </summary>
    public required int FileCount { get; init; }

    /// <summary>
    /// Size of the files of the category together in bytes.
    /// </summary>
    public required long TotalSizeBytes { get; init; }

    /// <summary>
    /// Whether clients select the category by default; never for UnknownFiles.
    /// </summary>
    public required bool IsPreselected { get; init; }

    /// <summary>
    /// How the files of the category go.
    /// </summary>
    public required IReadOnlyList<LibraryCleanupRemovalDto> Removals { get; init; }
}
