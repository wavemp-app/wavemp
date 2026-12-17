namespace WaveMP.Core.Trash.Services;

/// <summary>
/// All files in the trash together.
/// </summary>
/// <param name="Count">Number of the files.</param>
/// <param name="TotalSize">Size of all files together in bytes.</param>
/// <param name="RetentionDays">How many days a file stays in the trash, by the current settings.</param>
public sealed record TrashSummary(int Count, long TotalSize, int RetentionDays);
