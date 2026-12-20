using WaveMP.Core.Metadata.Files;
using WaveMP.Core.Scanning.Discoveries;

namespace WaveMP.Core.Cleanup.Surveys;

/// <summary>
/// Walks a media folder for the clean-up: files the library does not use (by their extension), empty folders and
/// unfinished files of WaveMP. Never enters or offers hidden folders (the trash <c>.wavemp-trash</c> among them), the
/// folders the scan ignores (e.g. <c>@eaDir</c>), links and protected folders (the import folder, other media
/// folders); they and every hidden file count as content, so their parent folder is never empty. Hidden files are
/// never offered except the unfinished files of WaveMP, and neither are the files of the operating systems
/// <c>Thumbs.db</c> and <c>desktop.ini</c>.
/// </summary>
internal static class MediaFolderSurvey
{
    private static readonly StringComparison _pathComparison = OperatingSystem.IsWindows()
        ? StringComparison.OrdinalIgnoreCase
        : StringComparison.Ordinal;

    private static readonly HashSet<string> _systemFiles = new(StringComparer.OrdinalIgnoreCase)
    {
        "Thumbs.db",
        "desktop.ini",
    };

    private static readonly EnumerationOptions _options = new()
    {
        IgnoreInaccessible = true,
        RecurseSubdirectories = false,
        AttributesToSkip = FileAttributes.None,
    };

    /// <param name="rootPath">Absolute path of the media folder.</param>
    /// <param name="classifier">Decides which files the library uses.</param>
    /// <param name="protectedPaths">Absolute paths of folders that are never entered or removed.</param>
    /// <param name="staleBefore">Unfinished files of WaveMP changed before this time are left over.</param>
    /// <param name="cancellationToken">Stops the walk.</param>
    public static MediaFolderFindings Survey(
        string rootPath,
        MediaKindClassifier classifier,
        IReadOnlyCollection<string> protectedPaths,
        DateTimeOffset staleBefore,
        CancellationToken cancellationToken)
    {
        Walk walk = new(classifier, [.. protectedPaths.Select(Normalize)], staleBefore.UtcDateTime, cancellationToken);
        walk.Visit(new DirectoryInfo(rootPath), string.Empty);
        return new MediaFolderFindings(
            [.. walk.UnknownFiles.OrderBy(entry => entry.RelativePath, StringComparer.Ordinal)],
            [.. walk.EmptyFolders
                .OrderByDescending(entry => entry.RelativePath.Count(character => character == '/'))
                .ThenBy(entry => entry.RelativePath, StringComparer.Ordinal)],
            [.. walk.Leftovers.OrderBy(entry => entry.RelativePath, StringComparer.Ordinal)]);
    }

    /// <summary>
    /// Whether a path is one of the protected folders or lies in one.
    /// </summary>
    public static bool IsProtected(string fullPath, IEnumerable<string> protectedPaths)
    {
        return IsInside(Normalize(fullPath), protectedPaths.Select(Normalize));
    }

    /// <summary>
    /// The absolute path without a separator at its end.
    /// </summary>
    public static string Normalize(string path)
    {
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
    }

    private static bool IsInside(string path, IEnumerable<string> folders)
    {
        return folders.Any(folder => string.Equals(path, folder, _pathComparison)
            || path.StartsWith(folder + Path.DirectorySeparatorChar, _pathComparison));
    }

    private static bool IsLink(FileSystemInfo entry)
    {
        return entry.LinkTarget is not null || entry.Attributes.HasFlag(FileAttributes.ReparsePoint);
    }

    private static string Combine(string relativePath, string name)
    {
        return relativePath.Length == 0 ? name : relativePath + "/" + name;
    }

    private sealed class Walk(
        MediaKindClassifier classifier,
        IReadOnlyList<string> protectedPaths,
        DateTime staleBefore,
        CancellationToken cancellationToken)
    {
        public List<SurveyedEntry> UnknownFiles { get; } = [];

        public List<SurveyedEntry> EmptyFolders { get; } = [];

        public List<SurveyedEntry> Leftovers { get; } = [];

        /// <summary>
        /// Visits a folder and its subfolders; returns whether the folder holds nothing but empty folders.
        /// </summary>
        public bool Visit(DirectoryInfo directory, string relativePath)
        {
            cancellationToken.ThrowIfCancellationRequested();
            FileSystemInfo[] entries;
            try
            {
                entries = [.. directory.EnumerateFileSystemInfos("*", _options)];
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // A folder that cannot be read is never empty.
                return false;
            }

            bool empty = true;
            foreach (FileSystemInfo entry in entries)
            {
                string entryPath = Combine(relativePath, entry.Name);
                if (entry is DirectoryInfo folder)
                {
                    if (IsLink(folder) || IgnoredNames.IsIgnored(folder.Name) || IsProtected(folder.FullName))
                    {
                        empty = false;
                    }
                    else if (Visit(folder, entryPath))
                    {
                        EmptyFolders.Add(new SurveyedEntry(entryPath, 0, TimeOf(folder)));
                    }
                    else
                    {
                        empty = false;
                    }

                    continue;
                }

                empty = false;
                if (entry is FileInfo file && !IsLink(file))
                {
                    Look(file, entryPath);
                }
            }

            return empty;
        }

        private void Look(FileInfo file, string relativePath)
        {
            if (file.Name.StartsWith(MediaFolderFiles.TemporaryPrefix, StringComparison.OrdinalIgnoreCase))
            {
                if (file.LastWriteTimeUtc < staleBefore)
                {
                    Leftovers.Add(new SurveyedEntry(relativePath, file.Length, TimeOf(file)));
                }

                return;
            }

            if (!IgnoredNames.IsIgnored(file.Name) && !_systemFiles.Contains(file.Name)
                && classifier.Classify(file.Name) is null)
            {
                UnknownFiles.Add(new SurveyedEntry(relativePath, file.Length, TimeOf(file)));
            }
        }

        private bool IsProtected(string fullPath)
        {
            return IsInside(Normalize(fullPath), protectedPaths);
        }

        private static DateTimeOffset TimeOf(FileSystemInfo entry)
        {
            return new DateTimeOffset(entry.LastWriteTimeUtc, TimeSpan.Zero);
        }
    }
}
