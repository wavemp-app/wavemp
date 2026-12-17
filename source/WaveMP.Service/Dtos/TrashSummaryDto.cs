namespace WaveMP.Service.Dtos;

/// <summary>
/// All files in the trash together.
/// </summary>
public sealed class TrashSummaryDto
{
    /// <summary>
    /// Number of the files in the trash.
    /// </summary>
    public required int Count { get; init; }

    /// <summary>
    /// Size of all files in the trash together in bytes.
    /// </summary>
    public required long TotalSizeBytes { get; init; }

    /// <summary>
    /// How many days a file stays in the trash before it is deleted for good (see GetTrashSettings).
    /// </summary>
    public required int RetentionDays { get; init; }
}
