namespace WaveMP.Service.Dtos;

/// <summary>
/// All exports of the database in the backup folder together.
/// </summary>
public sealed class BackupSummaryDto
{
    /// <summary>
    /// Number of the exports.
    /// </summary>
    public required int Count { get; init; }

    /// <summary>
    /// Size of all exports together in bytes.
    /// </summary>
    public required long TotalSizeBytes { get; init; }
}
