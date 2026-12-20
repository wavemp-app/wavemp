using WaveMP.Core.Cleanup.Categories;
using WaveMP.Core.Cleanup.Plans;
using WaveMP.Data.Queries;

namespace WaveMP.Core.Cleanup.Services;

/// <summary>
/// The clean-up of the library for admins: finds files without a link to the library (see
/// <see cref="CleanupCategory"/>), shows them per category and removes the categories the admin selects. Files of the
/// media folders go into their trash, files of the data folder are deleted and the cache is cleared. The trash
/// folders and the import folder are never touched.
/// </summary>
public interface ILibraryCleanupService
{
    /// <summary>
    /// Looks at the folders and counts the files of every category. Changes nothing.
    /// </summary>
    Task<CleanupOverview> PreviewAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// One page of the files of a category, as the last overview found them (looked at again if it is older than its
    /// lifetime or there was none). Changes nothing.
    /// </summary>
    Task<Page<CleanupItem>> ListAsync(
        CleanupCategory category,
        int offset,
        int limit,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Looks at the folders again and removes the files the categories have now. Waits a short time for a scan or an
    /// organize run that works on the media folders, otherwise removes nothing
    /// (<see cref="CleanupRemovalStatus.Busy"/>).
    /// </summary>
    Task<CleanupRemovalResult> RemoveAsync(
        IReadOnlyCollection<CleanupCategory> categories,
        CancellationToken cancellationToken = default);
}
