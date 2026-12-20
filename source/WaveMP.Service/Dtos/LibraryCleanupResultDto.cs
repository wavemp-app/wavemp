namespace WaveMP.Service.Dtos;

/// <summary>
/// What a removal of the clean-up of the library did.
/// </summary>
public sealed class LibraryCleanupResultDto
{
    /// <summary>
    /// The selected categories in the order the clean-up lists them.
    /// </summary>
    public required IReadOnlyList<LibraryCleanupCategoryResultDto> Categories { get; init; }

    /// <summary>
    /// Files (and empty folders) removed in all categories.
    /// </summary>
    public required int RemovedCount { get; init; }

    /// <summary>
    /// Size of the removed files together in bytes.
    /// </summary>
    public required long RemovedSizeBytes { get; init; }

    /// <summary>
    /// Files that stayed in all categories.
    /// </summary>
    public required int FailedCount { get; init; }
}
