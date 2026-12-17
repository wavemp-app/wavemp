namespace WaveMP.Core.Trash.Services;

/// <summary>
/// The outcome of emptying the trash.
/// </summary>
/// <param name="DeletedCount">Files deleted for good.</param>
/// <param name="FailedCount">Files that stay in the trash, because their source is not there or they cannot be
/// deleted.</param>
public sealed record TrashEmptyResult(int DeletedCount, int FailedCount);
