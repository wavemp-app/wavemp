using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WaveMP.Core.Caching.Services;
using WaveMP.Core.Caching.Stores;
using WaveMP.Core.Cleanup.Categories;
using WaveMP.Core.Cleanup.Options;
using WaveMP.Core.Cleanup.Plans;
using WaveMP.Core.Scanning.Scans;
using WaveMP.Core.Scanning.Writers;
using WaveMP.Core.Trash.Files;
using WaveMP.Data.Entities;
using WaveMP.Data.Queries;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Cleanup.Services;

/// <summary>
/// A removal holds the <see cref="LibraryMaintenanceLock"/> for its whole run, so no scan or organize run changes the
/// media folders meanwhile, and the <see cref="LibraryWriteLock"/> while it looks at the folders again and moves the
/// files. Then it reads the folders of the removed pictures and lyrics files again, so they leave the library.
/// </summary>
internal sealed class LibraryCleanupService(
    ICleanupPlanner planner,
    CleanupPlanCache planCache,
    IMediaFileTrash trash,
    ILibraryCleanupRepository repository,
    ICacheService cacheService,
    ICacheStore cacheStore,
    ILibraryScanner scanner,
    LibraryMaintenanceLock maintenanceLock,
    LibraryWriteLock writeLock,
    IOptions<LibraryCleanupOptions> options,
    TimeProvider timeProvider,
    ILogger<LibraryCleanupService> logger) : ILibraryCleanupService
{
    public async Task<CleanupOverview> PreviewAsync(CancellationToken cancellationToken = default)
    {
        CleanupPlan plan = await planner.PlanAsync(null, cancellationToken);
        planCache.Keep(plan);
        return CleanupOverview.Of(plan);
    }

    public async Task<Page<CleanupItem>> ListAsync(
        CleanupCategory category,
        int offset,
        int limit,
        CancellationToken cancellationToken = default)
    {
        CleanupPlan? plan = planCache.Find(timeProvider.GetUtcNow() - options.Value.PreviewLifetime);
        if (plan is null)
        {
            plan = await planner.PlanAsync(null, cancellationToken);
            planCache.Keep(plan);
        }

        IReadOnlyList<CleanupItem> items = plan.Of(category);
        return new Page<CleanupItem>([.. items.Skip(offset).Take(limit)], offset, limit, items.Count);
    }

    public async Task<CleanupRemovalResult> RemoveAsync(
        IReadOnlyCollection<CleanupCategory> categories,
        CancellationToken cancellationToken = default)
    {
        HashSet<CleanupCategory> selected = [.. categories];
        if (selected.Count == 0)
        {
            return new CleanupRemovalResult(CleanupRemovalStatus.Done, []);
        }

        IDisposable maintenance;
        using (var wait = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
        {
            wait.CancelAfter(options.Value.BusyWait);
            try
            {
                maintenance = await maintenanceLock.AcquireAsync(wait.Token);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return new CleanupRemovalResult(CleanupRemovalStatus.Busy, []);
            }
        }

        List<CleanupCategoryResult> results = [];
        HashSet<(Guid SourceId, string DirectoryPath)> changedFolders = [];
        using (maintenance)
        {
            using (await writeLock.AcquireAsync(cancellationToken))
            {
                CleanupPlan plan = await planner.PlanAsync(selected, cancellationToken);
                foreach (CleanupCategory category in CleanupCategories.All.Where(selected.Contains))
                {
                    results.Add(await RemoveAsync(category, plan.Of(category), changedFolders));
                }
            }

            await RefreshAsync(changedFolders);
        }

        planCache.Forget();
        CleanupRemovalResult result = new(CleanupRemovalStatus.Done, results);
        logger.LogInformation(
            "Cleaned up the library ({Categories}): {Removed} files removed ({Size} bytes), {Failed} kept",
            string.Join(", ", results.Select(entry => entry.Category)),
            result.RemovedCount,
            result.RemovedSize,
            result.FailedCount);
        return result;
    }

    /// <summary>
    /// Removes the files of one category. Not canceled any more: a removal that started goes through.
    /// </summary>
    private async Task<CleanupCategoryResult> RemoveAsync(
        CleanupCategory category,
        IReadOnlyList<CleanupItem> items,
        HashSet<(Guid SourceId, string DirectoryPath)> changedFolders)
    {
        if (category == CleanupCategory.Cache)
        {
            return await ClearCacheAsync();
        }

        Tally tally = new();
        foreach (IGrouping<Guid, CleanupItem> source in items
            .Where(item => item.Removal == CleanupRemoval.Trash && item.SourceId is not null)
            .GroupBy(item => item.SourceId!.Value))
        {
            await MoveIntoTrashAsync(source.Key, [.. source], tally);
            if (category is CleanupCategory.UnusedPictures or CleanupCategory.UnusedLyrics)
            {
                foreach (CleanupItem item in source)
                {
                    changedFolders.Add((source.Key, DirectoryOf(item.Path)));
                }
            }
        }

        List<Guid> removedEntries = [];
        foreach (CleanupItem item in items.Where(item => item.Removal == CleanupRemoval.Delete))
        {
            // Null: the file or folder is gone already; it counts neither way, but its entry goes as well.
            bool? removed = category == CleanupCategory.EmptyFolders ? DeleteFolder(item) : DeleteFile(item);
            if (removed is { } done)
            {
                tally.Count(item, done);
            }

            if (removed != false && item.EntryId is { } entryId)
            {
                removedEntries.Add(entryId);
            }
        }

        if (category == CleanupCategory.ReplacedPictureCopies)
        {
            await repository.RemoveReplacedPicturesAsync(removedEntries, CancellationToken.None);
        }
        else if (category == CleanupCategory.ReplacedLyricsCopies)
        {
            await repository.RemoveReplacedLyricsFilesAsync(removedEntries, CancellationToken.None);
        }

        return new CleanupCategoryResult(category, tally.Removed, tally.RemovedSize, tally.Failed);
    }

    /// <summary>
    /// Moves the files of a media folder into its trash together; if that fails, one by one, so a single file that
    /// cannot be moved keeps only itself. Files that are gone already are left out.
    /// </summary>
    private async Task MoveIntoTrashAsync(Guid sourceId, IReadOnlyList<CleanupItem> items, Tally tally)
    {
        CleanupItem[] present = [.. items.Where(item => File.Exists(item.FullPath))];
        if (present.Length == 0)
        {
            return;
        }

        TrashMoveResult moved = await trash.MoveAsync(
            sourceId,
            [.. present.Select(item => item.Path)],
            TrashReason.CleanedUp,
            CancellationToken.None);
        if (moved.IsMoved)
        {
            foreach (CleanupItem item in present)
            {
                tally.Count(item, removed: true);
            }

            return;
        }

        foreach (CleanupItem item in present)
        {
            TrashMoveResult single = await trash.MoveAsync(
                sourceId,
                [item.Path],
                TrashReason.CleanedUp,
                CancellationToken.None);
            if (single.Status == TrashMoveStatus.FileMissing)
            {
                continue;
            }

            tally.Count(item, single.IsMoved);
            if (!single.IsMoved)
            {
                logger.LogWarning(
                    "The file {Path} cannot be moved into the trash: {Status}",
                    item.Path,
                    single.Status);
            }
        }
    }

    /// <summary>
    /// Deletes a file of the data folder; null if it is gone already.
    /// </summary>
    private bool? DeleteFile(CleanupItem item)
    {
        try
        {
            if (!File.Exists(item.FullPath))
            {
                return null;
            }

            File.Delete(item.FullPath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(exception, "The file {Path} of the data folder cannot be deleted", item.Path);
            return false;
        }

        RemoveEmptyCopyFolder(item);
        return true;
    }

    /// <summary>
    /// Removes the folder of a copy of a replaced file once its last copy is gone.
    /// </summary>
    private static void RemoveEmptyCopyFolder(CleanupItem item)
    {
        if (item.Category is not (CleanupCategory.ReplacedPictureCopies or CleanupCategory.ReplacedLyricsCopies)
            || Path.GetDirectoryName(item.FullPath) is not { } folder)
        {
            return;
        }

        try
        {
            if (!Directory.EnumerateFileSystemEntries(folder).Any()
                && !string.Equals(Path.GetFileName(folder), "replaced", StringComparison.Ordinal))
            {
                Directory.Delete(folder, recursive: false);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // An empty folder that stays does no harm.
        }
    }

    /// <summary>
    /// Removes an empty folder of a media folder; a folder that is no longer empty or is a link stays. Null if it is
    /// gone already.
    /// </summary>
    private bool? DeleteFolder(CleanupItem item)
    {
        try
        {
            DirectoryInfo folder = new(item.FullPath);
            if (!folder.Exists)
            {
                return null;
            }

            if (folder.LinkTarget is not null
                || folder.Attributes.HasFlag(FileAttributes.ReparsePoint)
                || folder.EnumerateFileSystemInfos().Any())
            {
                return false;
            }

            folder.Delete(recursive: false);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(exception, "The empty folder {Path} cannot be removed", item.Path);
            return false;
        }
    }

    private async Task<CleanupCategoryResult> ClearCacheAsync()
    {
        CacheUsage before = cacheStore.GetUsage();
        await cacheService.ClearAsync(CancellationToken.None);
        CacheUsage after = cacheStore.GetUsage();
        int removed = Math.Max(0, before.EntryCount - after.EntryCount);
        return new CleanupCategoryResult(
            CleanupCategory.Cache,
            removed,
            Math.Max(0, before.SizeBytes - after.SizeBytes),
            Math.Min(after.EntryCount, before.EntryCount));
    }

    /// <summary>
    /// Reads the folders of the removed pictures and lyrics files again; if that fails, the next scan or the file
    /// watcher brings the library in line.
    /// </summary>
    private async Task RefreshAsync(HashSet<(Guid SourceId, string DirectoryPath)> folders)
    {
        if (folders.Count == 0)
        {
            return;
        }

        try
        {
            await scanner.RefreshFoldersAsync(
                [.. folders.Select(folder => new FolderRefresh(folder.SourceId, folder.DirectoryPath, []))],
                CancellationToken.None);
        }
        catch (Exception exception)
        {
            logger.LogWarning(
                exception,
                "The folders of the cleaned up files could not be read again; the next scan does it");
        }
    }

    private static string DirectoryOf(string relativePath)
    {
        int separator = relativePath.LastIndexOf('/');
        return separator < 0 ? string.Empty : relativePath[..separator];
    }

    private sealed class Tally
    {
        public int Removed { get; private set; }

        public long RemovedSize { get; private set; }

        public int Failed { get; private set; }

        public void Count(CleanupItem item, bool removed)
        {
            if (removed)
            {
                Removed++;
                RemovedSize += item.Size;
            }
            else
            {
                Failed++;
            }
        }
    }
}
