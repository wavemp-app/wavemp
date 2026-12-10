namespace WaveMP.Core.Backups.Files;

/// <summary>
/// All exports of the database in the backup folder together.
/// </summary>
/// <param name="Count">Number of the exports.</param>
/// <param name="TotalSizeBytes">Size of all exports together.</param>
public sealed record BackupSummary(int Count, long TotalSizeBytes);
