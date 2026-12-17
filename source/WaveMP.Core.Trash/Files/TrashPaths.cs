namespace WaveMP.Core.Trash.Files;

/// <summary>
/// Resolves relative paths (with <c>/</c>) inside a folder for the trash: no rooted paths, no empty names, no <c>.</c>
/// or <c>..</c>, and no folder or file on the way that is a symbolic link, junction or other reparse point, so moving a
/// file into the trash or back can never reach files outside the media folder.
/// </summary>
internal static class TrashPaths
{
    private static readonly StringComparison _pathComparison = OperatingSystem.IsWindows()
        ? StringComparison.OrdinalIgnoreCase
        : StringComparison.Ordinal;

    /// <summary>
    /// The absolute path of <paramref name="relativePath"/> inside <paramref name="rootPath"/>, if it is safe (see the
    /// class). Parts of the path that do not exist yet are fine.
    /// </summary>
    public static bool TryResolve(string rootPath, string relativePath, out string fullPath)
    {
        fullPath = string.Empty;
        if (string.IsNullOrEmpty(relativePath) || relativePath.Contains('\0', StringComparison.Ordinal))
        {
            return false;
        }

        string[] segments = relativePath.Split('/');
        if (segments.Any(segment => segment.Length == 0 || segment is "." or ".."
            || segment.Contains('\\', StringComparison.Ordinal)))
        {
            return false;
        }

        string native = relativePath.Replace('/', Path.DirectorySeparatorChar);
        if (Path.IsPathRooted(native))
        {
            return false;
        }

        string root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(rootPath));
        string candidate = Path.GetFullPath(Path.Combine(root, native));
        if (!candidate.StartsWith(root + Path.DirectorySeparatorChar, _pathComparison))
        {
            return false;
        }

        string current = root;
        foreach (string segment in segments)
        {
            current = Path.Combine(current, segment);
            if (IsLink(current))
            {
                return false;
            }
        }

        fullPath = candidate;
        return true;
    }

    /// <summary>
    /// Whether an existing file or folder is a symbolic link, junction or other reparse point; <c>false</c> if it does
    /// not exist.
    /// </summary>
    public static bool IsLink(string path)
    {
        try
        {
            FileSystemInfo? info = Directory.Exists(path)
                ? new DirectoryInfo(path)
                : File.Exists(path) ? new FileInfo(path) : null;
            if (info is null)
            {
                // A dangling link exists as an entry without a target.
                return new FileInfo(path).LinkTarget is not null;
            }

            return info.LinkTarget is not null || info.Attributes.HasFlag(FileAttributes.ReparsePoint);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Unreadable entries are not trusted.
            return true;
        }
    }

    /// <summary>
    /// The path relative to <paramref name="rootPath"/> with <c>/</c> as separator.
    /// </summary>
    public static string RelativeTo(string rootPath, string fullPath)
    {
        return Path.GetRelativePath(rootPath, fullPath).Replace(Path.DirectorySeparatorChar, '/');
    }

    /// <summary>
    /// Removes <paramref name="folder"/> and its parents up to and including <paramref name="stopAt"/> as long as they
    /// are empty. Folders that cannot be removed stay.
    /// </summary>
    public static void RemoveEmptyFolders(string stopAt, string folder)
    {
        string stop = Path.TrimEndingDirectorySeparator(Path.GetFullPath(stopAt));
        string current = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        while (current.StartsWith(stop, _pathComparison) && current.Length >= stop.Length)
        {
            try
            {
                if (!Directory.Exists(current) || Directory.EnumerateFileSystemEntries(current).Any())
                {
                    return;
                }

                Directory.Delete(current, recursive: false);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                return;
            }

            if (current.Length == stop.Length)
            {
                return;
            }

            current = Path.GetDirectoryName(current) ?? stop;
        }
    }
}
