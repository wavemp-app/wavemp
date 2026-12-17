namespace WaveMP.Core.Trash.Services;

/// <summary>
/// The outcome of a clean-up of the trash, part of the run history of its job.
/// </summary>
/// <param name="DeletedCount">Files whose time in the trash ran out and that were deleted for good.</param>
/// <param name="RecordedCount">Files found in a trash folder without an entry, which now have one.</param>
/// <param name="DroppedCount">Entries removed because their file is no longer in the trash folder or their source no
/// longer exists.</param>
/// <param name="FailedCount">Expired files that could not be deleted; the next clean-up tries again.</param>
public sealed record TrashCleanupResult(int DeletedCount, int RecordedCount, int DroppedCount, int FailedCount);
