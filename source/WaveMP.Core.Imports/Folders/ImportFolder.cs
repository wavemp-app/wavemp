using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WaveMP.Core.Imports.Options;
using WaveMP.Core.Organizing.Files;
using WaveMP.Core.Scanning.Discoveries;
using WaveMP.Data.Entities;

namespace WaveMP.Core.Imports.Folders;

/// <summary>
/// The watched import folder (<c>IMPORT_PATH</c>, <c>/import</c> in the container) on disk: its files, its state and
/// the folder <c>_failed</c>, which takes the files that were not imported together with a text file that names the
/// reason. Hidden files and the folders of NAS systems (as the scan skips them), files of unfinished downloads and the
/// folder <c>_failed</c> itself are never taken.
/// </summary>
public sealed class ImportFolder(
    IOptions<ImportOptions> options,
    IMediaWriteProbe writeProbe,
    INoReplaceFileMover mover,
    ILogger<ImportFolder> logger)
{
    /// <summary>
    /// The folder in the import folder that takes the files that were not imported.
    /// </summary>
    public const string FailedFolderName = "_failed";

    /// <summary>
    /// Extensions of files that a download or copy program is still writing; they get their real name at the end.
    /// </summary>
    private static readonly HashSet<string> _unfinishedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".part",
        ".partial",
        ".crdownload",
        ".download",
        ".tmp",
        ".!qb",
        ".!ut",
    };

    /// <summary>
    /// Files of the operating systems that are no media and stay where they are.
    /// </summary>
    private static readonly HashSet<string> _systemFiles = new(StringComparer.OrdinalIgnoreCase)
    {
        "Thumbs.db",
        "desktop.ini",
    };

    /// <summary>
    /// Absolute path of the import folder.
    /// </summary>
    public string RootPath => options.Value.FolderPath;

    /// <summary>
    /// Whether the folder exists and can be written.
    /// </summary>
    public ImportFolderState Probe()
    {
        return writeProbe.Probe(RootPath) switch
        {
            MediaFolderState.Missing => ImportFolderState.Missing,
            MediaFolderState.ReadOnly => ImportFolderState.NotWritable,
            _ => ImportFolderState.Watching,
        };
    }

    /// <summary>
    /// The absolute path of a file of the import folder.
    /// </summary>
    public string FullPathOf(string relativePath)
    {
        return Path.Combine(RootPath, relativePath.Replace('/', Path.DirectorySeparatorChar));
    }

    /// <summary>
    /// Whether a relative path (with <c>/</c>) is one the import folder never takes: in <c>_failed</c>, hidden, in a
    /// folder of a NAS system, an unfinished download or a file of the operating system.
    /// </summary>
    public static bool IsIgnored(string relativePath)
    {
        string[] parts = relativePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0
            || string.Equals(parts[0], FailedFolderName, StringComparison.OrdinalIgnoreCase)
            || parts.Any(IgnoredNames.IsIgnored))
        {
            return true;
        }

        string name = parts[^1];
        return name.StartsWith("~$", StringComparison.Ordinal)
            || _systemFiles.Contains(name)
            || _unfinishedExtensions.Contains(Path.GetExtension(name));
    }

    /// <summary>
    /// The files of the import folder and its subfolders that may be taken; nothing if the folder is missing. Folders
    /// that cannot be read are skipped.
    /// </summary>
    public IReadOnlyList<ImportFolderFile> ListFiles()
    {
        List<ImportFolderFile> files = [];
        DirectoryInfo root = new(RootPath);
        if (!root.Exists)
        {
            return files;
        }

        EnumerationOptions enumeration = new()
        {
            RecurseSubdirectories = false,
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.ReparsePoint,
            ReturnSpecialDirectories = false,
        };
        Stack<(DirectoryInfo Folder, string Relative)> pending = new();
        pending.Push((root, string.Empty));
        while (pending.TryPop(out (DirectoryInfo Folder, string Relative) current))
        {
            try
            {
                foreach (FileSystemInfo entry in current.Folder.EnumerateFileSystemInfos("*", enumeration))
                {
                    string relative = current.Relative.Length == 0
                        ? entry.Name
                        : current.Relative + "/" + entry.Name;
                    if (IsIgnored(relative))
                    {
                        continue;
                    }

                    if (entry is DirectoryInfo folder)
                    {
                        pending.Push((folder, relative));
                    }
                    else if (entry is FileInfo file)
                    {
                        files.Add(new ImportFolderFile(relative, file.Length, file.LastWriteTimeUtc));
                    }
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // E.g. the folder was moved away while it was read; the next look finds the rest.
                logger.LogDebug(exception, "The folder {Folder} of the import folder cannot be read", current.Folder);
            }
        }

        return files;
    }

    /// <summary>
    /// The number of files in <c>_failed</c>, without the text files that name the reasons.
    /// </summary>
    public int CountFailed()
    {
        string failed = Path.Combine(RootPath, FailedFolderName);
        if (!Directory.Exists(failed))
        {
            return 0;
        }

        try
        {
            EnumerationOptions enumeration = new() { RecurseSubdirectories = true, IgnoreInaccessible = true };
            return Directory.EnumerateFiles(failed, "*", enumeration)
                .Count(path => !IsFailureNote(path) && !Path.GetFileName(path).StartsWith('.'));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogDebug(exception, "The folder {Folder} cannot be read", failed);
            return 0;
        }
    }

    /// <summary>
    /// Moves the file of an import that was rejected or failed into <c>_failed</c>, at the same place below it as in
    /// the import folder (with a number if that name is taken), and writes the text file with the reason next to it.
    /// Returns its new place (relative to the import folder, with <c>/</c>), or <c>null</c> if the file is gone or
    /// cannot be moved.
    /// </summary>
    public string? MoveToFailed(ImportItem item, ImportErrorCode code, DateTimeOffset time)
    {
        if (item.OriginPath is not { } originPath)
        {
            return null;
        }

        string source = FullPathOf(originPath);
        if (!File.Exists(source))
        {
            return null;
        }

        int slash = originPath.LastIndexOf('/');
        string folder = slash < 0 ? FailedFolderName : FailedFolderName + "/" + originPath[..slash];
        string name = originPath[(slash + 1)..];
        try
        {
            Directory.CreateDirectory(FullPathOf(folder));
            for (int attempt = 1; attempt <= 100; attempt++)
            {
                string candidate = folder + "/" + NumberedName(name, attempt);
                if (File.Exists(FullPathOf(candidate) + ImportFailureNotes.Extension))
                {
                    continue;
                }

                FileMoveResult moved = mover.Move(source, FullPathOf(candidate));
                switch (moved.Status)
                {
                    case FileMoveStatus.Moved:
                        WriteNote(candidate, ImportFailureNotes.TextOf(item, code, time));
                        RemoveEmptyFolders(originPath);
                        return candidate;
                    case FileMoveStatus.TargetExists:
                        continue;
                    case FileMoveStatus.SourceMissing:
                        return null;
                    default:
                        logger.LogWarning(
                            "The file {File} of the import folder cannot be moved into {Folder} (error {Error})",
                            originPath,
                            FailedFolderName,
                            moved.ErrorNumber);
                        return null;
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(
                exception,
                "The file {File} of the import folder cannot be moved into {Folder}",
                originPath,
                FailedFolderName);
            return null;
        }

        logger.LogWarning("No free name for {File} in {Folder}", originPath, FailedFolderName);
        return null;
    }

    /// <summary>
    /// Removes the folders of a file of the import folder that are empty now that the file is gone, from the inside
    /// out; never the import folder itself and never <c>_failed</c>.
    /// </summary>
    public void RemoveEmptyFolders(string relativePath)
    {
        string current = relativePath;
        while (current.LastIndexOf('/') is var slash and > 0)
        {
            current = current[..slash];
            if (string.Equals(current, FailedFolderName, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            string path = FullPathOf(current);
            try
            {
                if (!Directory.Exists(path) || Directory.EnumerateFileSystemEntries(path).Any())
                {
                    return;
                }

                Directory.Delete(path, recursive: false);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Something new arrived in the meantime, or the folder belongs to somebody else: it stays.
                logger.LogDebug(exception, "The empty folder {Folder} of the import folder stays", current);
                return;
            }
        }
    }

    private void WriteNote(string relativePath, string text)
    {
        string path = FullPathOf(relativePath) + ImportFailureNotes.Extension;
        try
        {
            File.WriteAllText(path, text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(exception, "The reason for {File} cannot be written", relativePath);
        }
    }

    private static bool IsFailureNote(string path)
    {
        return path.EndsWith(ImportFailureNotes.Extension, StringComparison.OrdinalIgnoreCase)
            && File.Exists(path[..^ImportFailureNotes.Extension.Length]);
    }

    /// <summary>
    /// The name itself for the first attempt, then with a number before the extension: <c>Song (2).flac</c>.
    /// </summary>
    private static string NumberedName(string name, int attempt)
    {
        if (attempt == 1)
        {
            return name;
        }

        string extension = Path.GetExtension(name);
        return $"{name[..^extension.Length]} ({attempt}){extension}";
    }
}
