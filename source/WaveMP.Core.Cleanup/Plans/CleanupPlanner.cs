using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WaveMP.Core.Caching.Stores;
using WaveMP.Core.Cleanup.Categories;
using WaveMP.Core.Cleanup.Surveys;
using WaveMP.Core.Images.Options;
using WaveMP.Core.Images.Usages;
using WaveMP.Core.Imports.Options;
using WaveMP.Core.Library.Covers;
using WaveMP.Core.Library.Options;
using WaveMP.Core.Lyrics.Options;
using WaveMP.Core.Metadata.Files;
using WaveMP.Core.Metadata.Sources;
using WaveMP.Core.Scanning.Discoveries;
using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Settings.Snapshots;
using WaveMP.Core.Trash.Files;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Cleanup.Plans;

/// <summary>
/// Only active media folders that are there are looked at, and never the trash folders and the import folder. Files
/// of the library that the database names are only offered while they are on the disk.
/// </summary>
internal sealed class CleanupPlanner(
    IMediaSourceCatalog sources,
    IPictureUsageService pictures,
    ILibraryCleanupRepository repository,
    IOnlineMetadataRepository onlineMetadata,
    IOnlineCoverFiles onlineCovers,
    IOrganizeRepository organize,
    ICacheStore cache,
    ISettingsSnapshot<LibrarySettings> librarySettings,
    IOptions<LibraryImageOptions> imageOptions,
    IOptions<LyricsOptions> lyricsOptions,
    IOptions<OnlineCoverOptions> onlineCoverOptions,
    IOptions<ImportOptions> importOptions,
    TimeProvider timeProvider,
    ILogger<CleanupPlanner> logger) : ICleanupPlanner
{
    private static readonly EnumerationOptions _allFiles = new()
    {
        RecurseSubdirectories = true,
        IgnoreInaccessible = true,
        AttributesToSkip = FileAttributes.ReparsePoint,
    };

    private static readonly EnumerationOptions _topFiles = new()
    {
        RecurseSubdirectories = false,
        IgnoreInaccessible = true,
        AttributesToSkip = FileAttributes.ReparsePoint,
    };

    public async Task<CleanupPlan> PlanAsync(
        IReadOnlySet<CleanupCategory>? categories,
        CancellationToken cancellationToken = default)
    {
        IReadOnlySet<CleanupCategory> wanted = categories ?? CleanupCategories.All.ToHashSet();
        DateTimeOffset now = timeProvider.GetUtcNow();
        List<MediaSourceInfo> available = [.. sources.Sources
            .Where(source => source.IsActive && Directory.Exists(source.RootPath))
            .Where(source => !MediaFolderSurvey.IsProtected(source.RootPath, [ImportFolderPath()]))];
        Dictionary<CleanupCategory, IReadOnlyList<CleanupItem>> items = [];

        if (wanted.Contains(CleanupCategory.UnusedPictures))
        {
            PictureFileUsage usage = await pictures.GetAsync(cancellationToken);
            items[CleanupCategory.UnusedPictures] = FromLibrary(
                CleanupCategory.UnusedPictures,
                available,
                usage.Unused.Select(file => new CleanupFileRow(
                    file.MediaFileId,
                    file.SourceId,
                    file.RelativePath,
                    file.Size,
                    file.ModifiedAt)));
        }

        if (wanted.Contains(CleanupCategory.UnusedLyrics))
        {
            items[CleanupCategory.UnusedLyrics] = FromLibrary(
                CleanupCategory.UnusedLyrics,
                available,
                await repository.ListLyricsFilesWithoutTrackAsync(cancellationToken));
        }

        if (wanted.Contains(CleanupCategory.ReplacedPictureCopies))
        {
            items[CleanupCategory.ReplacedPictureCopies] = Copies(
                CleanupCategory.ReplacedPictureCopies,
                imageOptions.Value.RootPath,
                imageOptions.Value.ReplacedPath,
                await repository.ListReplacedPictureCopiesAsync(cancellationToken));
        }

        if (wanted.Contains(CleanupCategory.ReplacedLyricsCopies))
        {
            items[CleanupCategory.ReplacedLyricsCopies] = Copies(
                CleanupCategory.ReplacedLyricsCopies,
                lyricsOptions.Value.RootPath,
                lyricsOptions.Value.ReplacedPath,
                await repository.ListReplacedLyricsCopiesAsync(cancellationToken));
        }

        if (wanted.Contains(CleanupCategory.OnlineCoversWithoutOwner))
        {
            items[CleanupCategory.OnlineCoversWithoutOwner] = await OnlineCoversAsync(cancellationToken);
        }

        if (wanted.Overlaps(CleanupCategories.MediaFolderWalk))
        {
            await SurveyAsync(wanted, available, now, items, cancellationToken);
        }

        if (wanted.Contains(CleanupCategory.Cache))
        {
            items[CleanupCategory.Cache] = CacheFiles();
        }

        return new CleanupPlan(items, now);
    }

    private string ImportFolderPath()
    {
        return importOptions.Value.FolderPath;
    }

    /// <summary>
    /// Files the database names: only those of an available media folder that are on the disk and outside the trash
    /// and the import folder, with their size and time on the disk.
    /// </summary>
    private List<CleanupItem> FromLibrary(
        CleanupCategory category,
        IReadOnlyList<MediaSourceInfo> available,
        IEnumerable<CleanupFileRow> files)
    {
        var byId = available.ToDictionary(source => source.Id);
        List<CleanupItem> items = [];
        foreach (CleanupFileRow file in files)
        {
            if (!byId.TryGetValue(file.SourceId, out MediaSourceInfo? source)
                || TrashFolder.IsInside(file.RelativePath)
                || ToFullPath(source.RootPath, file.RelativePath) is not { } fullPath
                || MediaFolderSurvey.IsProtected(fullPath, [ImportFolderPath()]))
            {
                continue;
            }

            FileInfo info = new(fullPath);
            if (!info.Exists || info.LinkTarget is not null)
            {
                continue;
            }

            items.Add(new CleanupItem(
                category,
                CleanupRemoval.Trash,
                source.Id,
                source.Name,
                file.RelativePath,
                info.Length,
                new DateTimeOffset(info.LastWriteTimeUtc, TimeSpan.Zero))
            {
                FullPath = fullPath,
            });
        }

        return Sorted(items);
    }

    /// <summary>
    /// The copies of replaced files: every file in the folder of the copies, with its entry if it has one.
    /// </summary>
    private List<CleanupItem> Copies(
        CleanupCategory category,
        string areaPath,
        string copiesPath,
        IReadOnlyList<ReplacedCopyRow> entries)
    {
        Dictionary<string, Guid> byPath = new(StringComparer.Ordinal);
        foreach (ReplacedCopyRow entry in entries)
        {
            byPath.TryAdd(entry.CopyPath, entry.Id);
        }

        return Sorted([.. DataFiles(category, areaPath, copiesPath, _allFiles, _ => true).Select(item =>
        {
            string copyPath = Path.GetRelativePath(copiesPath, item.FullPath).Replace(Path.DirectorySeparatorChar, '/');
            return byPath.TryGetValue(copyPath, out Guid id) ? item with { EntryId = id } : item;
        })]);
    }

    private async Task<List<CleanupItem>> OnlineCoversAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<string> stored = onlineCovers.ListFileNames();
        if (stored.Count == 0)
        {
            return [];
        }

        IReadOnlySet<string> known = await onlineMetadata.ListOnlineCoverFileNamesAsync(cancellationToken);
        HashSet<string> orphans = [.. stored.Where(name => !known.Contains(name))];
        string root = onlineCoverOptions.Value.RootPath;
        return Sorted(DataFiles(
            CleanupCategory.OnlineCoversWithoutOwner,
            root,
            root,
            _topFiles,
            file => orphans.Contains(file.Name)));
    }

    /// <summary>
    /// Walks the media folders once for the empty folders, the unknown files and the unfinished files, and adds the
    /// unfinished files of the data folder.
    /// </summary>
    private async Task SurveyAsync(
        IReadOnlySet<CleanupCategory> wanted,
        IReadOnlyList<MediaSourceInfo> available,
        DateTimeOffset now,
        Dictionary<CleanupCategory, IReadOnlyList<CleanupItem>> items,
        CancellationToken cancellationToken)
    {
        DateTimeOffset staleBefore = now - MediaFolderFiles.StaleAfter;
        HashSet<(Guid, string)> busyFolders = wanted.Contains(CleanupCategory.Leftovers)
            ? await RunningOrganizeFoldersAsync(cancellationToken)
            : [];
        MediaKindClassifier classifier = new(librarySettings.Current);
        List<CleanupItem> unknown = [];
        List<CleanupItem> empty = [];
        List<CleanupItem> leftovers = [];
        foreach (MediaSourceInfo source in available)
        {
            // Other media folders inside this one are walked as their own.
            List<string> protectedPaths =
            [
                ImportFolderPath(),
                TrashFolder.PathIn(source.RootPath),
                .. sources.Sources
                    .Where(other => other.Id != source.Id)
                    .Select(other => other.RootPath)
                    .Where(path => !string.Equals(
                        MediaFolderSurvey.Normalize(path),
                        MediaFolderSurvey.Normalize(source.RootPath),
                        StringComparison.Ordinal)),
            ];
            MediaFolderFindings findings = await Task.Run(
                () => MediaFolderSurvey.Survey(
                    source.RootPath,
                    classifier,
                    protectedPaths,
                    staleBefore,
                    cancellationToken),
                cancellationToken);
            unknown.AddRange(findings.UnknownFiles.Select(entry =>
                FromSurvey(CleanupCategory.UnknownFiles, CleanupRemoval.Trash, source, entry)));
            empty.AddRange(findings.EmptyFolders.Select(entry =>
                FromSurvey(CleanupCategory.EmptyFolders, CleanupRemoval.Delete, source, entry)));
            leftovers.AddRange(findings.Leftovers
                .Where(entry => !busyFolders.Contains((source.Id, DirectoryOf(entry.RelativePath))))
                .Select(entry => FromSurvey(CleanupCategory.Leftovers, CleanupRemoval.Trash, source, entry)));
        }

        if (wanted.Contains(CleanupCategory.UnknownFiles))
        {
            items[CleanupCategory.UnknownFiles] = Sorted(unknown);
        }

        if (wanted.Contains(CleanupCategory.EmptyFolders))
        {
            // Kept in the order of the walk: the deepest folders first, so a folder is empty when its turn comes.
            items[CleanupCategory.EmptyFolders] = empty;
        }

        if (wanted.Contains(CleanupCategory.Leftovers))
        {
            leftovers = Sorted(leftovers);
            leftovers.AddRange(DataLeftovers(staleBefore));
            items[CleanupCategory.Leftovers] = leftovers;
        }
    }

    /// <summary>
    /// The unfinished files of the data folder: conversions of pictures and online covers that were never finished.
    /// </summary>
    private List<CleanupItem> DataLeftovers(DateTimeOffset staleBefore)
    {
        DateTime limit = staleBefore.UtcDateTime;
        string onlineRoot = onlineCoverOptions.Value.RootPath;
        return Sorted([
            .. DataFiles(
                CleanupCategory.Leftovers,
                imageOptions.Value.RootPath,
                imageOptions.Value.TemporaryPath,
                _allFiles,
                file => file.LastWriteTimeUtc < limit),
            .. DataFiles(
                CleanupCategory.Leftovers,
                onlineRoot,
                onlineRoot,
                _topFiles,
                file => file.LastWriteTimeUtc < limit
                    && file.Name.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase)),
        ]);
    }

    /// <summary>
    /// The folders that organize items still running hold (a stop of the server interrupted them): their hidden files
    /// may be needed to put the files back on the next start.
    /// </summary>
    private async Task<HashSet<(Guid, string)>> RunningOrganizeFoldersAsync(CancellationToken cancellationToken)
    {
        HashSet<(Guid, string)> folders = [];
        foreach (OrganizeItem item in await organize.ListRunningItemsAsync(cancellationToken))
        {
            foreach (OrganizeFileMove move in item.Moves)
            {
                foreach (string path in new[] { move.FromPath, move.ToPath, move.TempPath }.OfType<string>())
                {
                    folders.Add((move.SourceId, DirectoryOf(path)));
                }
            }
        }

        return folders;
    }

    private List<CleanupItem> CacheFiles()
    {
        string root = Path.GetDirectoryName(Path.GetFullPath(cache.RootPath)) ?? cache.RootPath;
        return [.. cache.ListFiles().Select(file => new CleanupItem(
            CleanupCategory.Cache,
            CleanupRemoval.Clear,
            null,
            null,
            ToDisplayPath(root, Path.Combine(cache.GetAreaPath(file.Area), file.Name)),
            file.Size,
            file.LastUsedAt))];
    }

    /// <summary>
    /// The files below a folder of the data folder that the filter takes, shown relative to the data folder (the
    /// parent of <paramref name="areaPath"/>).
    /// </summary>
    private List<CleanupItem> DataFiles(
        CleanupCategory category,
        string areaPath,
        string folder,
        EnumerationOptions enumeration,
        Func<FileInfo, bool> filter)
    {
        if (!Directory.Exists(folder))
        {
            return [];
        }

        string root = Path.GetDirectoryName(Path.GetFullPath(areaPath)) ?? areaPath;
        List<CleanupItem> found = [];
        try
        {
            foreach (FileInfo file in new DirectoryInfo(folder).EnumerateFiles("*", enumeration))
            {
                if (file.LinkTarget is null && filter(file))
                {
                    found.Add(new CleanupItem(
                        category,
                        CleanupRemoval.Delete,
                        null,
                        null,
                        ToDisplayPath(root, file.FullName),
                        file.Length,
                        new DateTimeOffset(file.LastWriteTimeUtc, TimeSpan.Zero))
                    {
                        FullPath = file.FullName,
                    });
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(exception, "The folder {Folder} of the data folder cannot be read completely", folder);
        }

        return found;
    }

    private static CleanupItem FromSurvey(
        CleanupCategory category,
        CleanupRemoval removal,
        MediaSourceInfo source,
        SurveyedEntry entry)
    {
        return new CleanupItem(
            category,
            removal,
            source.Id,
            source.Name,
            entry.RelativePath,
            entry.Size,
            entry.ModifiedAt)
        {
            FullPath = Path.Combine(source.RootPath, entry.RelativePath.Replace('/', Path.DirectorySeparatorChar)),
        };
    }

    /// <summary>
    /// The absolute path of a relative path of the library inside its media folder, or <c>null</c> if it would leave
    /// the folder.
    /// </summary>
    private static string? ToFullPath(string rootPath, string relativePath)
    {
        if (relativePath.Length == 0 || relativePath.Split('/').Any(segment => segment is "" or "." or ".."))
        {
            return null;
        }

        string root = MediaFolderSurvey.Normalize(rootPath);
        string fullPath = Path.GetFullPath(Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar)));
        return fullPath.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal) ? fullPath : null;
    }

    private static string ToDisplayPath(string root, string fullPath)
    {
        return Path.GetRelativePath(root, fullPath).Replace(Path.DirectorySeparatorChar, '/');
    }

    private static string DirectoryOf(string relativePath)
    {
        int separator = relativePath.LastIndexOf('/');
        return separator < 0 ? string.Empty : relativePath[..separator];
    }

    private static List<CleanupItem> Sorted(IEnumerable<CleanupItem> items)
    {
        return [.. items
            .OrderBy(item => item.SourceName, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(item => item.SourceId)
            .ThenBy(item => item.Path, StringComparer.Ordinal)];
    }
}
