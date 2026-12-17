using WaveMP.Data.Queries;

namespace WaveMP.Core.Trash.Services;

/// <summary>
/// The trash of the media folders for admins: lists the files in it, restores them, deletes them for good, and
/// cleans it up (expired files, files without entry, entries without file).
/// </summary>
public interface ITrashService
{
    Task<Page<TrashedFileItem>> ListAsync(TrashListRequest request, CancellationToken cancellationToken = default);

    Task<TrashSummary> SummarizeAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Puts a file back at its original path. Never replaces a file that is there.
    /// </summary>
    Task<TrashRestoreStatus> RestoreAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes a file of the trash for good.
    /// </summary>
    Task<TrashDeleteStatus> DeleteAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes every file of the trash for good that has an entry.
    /// </summary>
    Task<TrashEmptyResult> EmptyAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// The clean-up of the trash (job <c>trash-cleanup</c>): records files of the trash folders without an entry,
    /// drops entries whose file or source is gone, and deletes the files whose time in the trash ran out. Sources whose
    /// folder is not there (e.g. a disk that is not mounted) are left alone.
    /// </summary>
    Task<TrashCleanupResult> CleanUpAsync(CancellationToken cancellationToken = default);
}
