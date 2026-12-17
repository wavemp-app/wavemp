namespace WaveMP.Data.Repositories;

/// <summary>
/// All files in the trash together.
/// </summary>
/// <param name="Count">Number of the files.</param>
/// <param name="TotalSize">Size of all files together in bytes.</param>
public sealed record TrashedFileSummary(int Count, long TotalSize);
