using Microsoft.Extensions.Logging;
using WaveMP.Core.Metadata.Files;
using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Settings.Snapshots;

namespace WaveMP.Core.Images.Files;

internal sealed class MediaFolderPictures(
    IMediaFileLocator locator,
    ISettingsSnapshot<LibrarySettings> librarySettings,
    IReplacedPictureArchive archive,
    TimeProvider timeProvider,
    ILogger<MediaFolderPictures> logger) : IMediaFolderPictures
{
    public Task<PictureWriteResult> AddAsync(
        PictureTarget target,
        ReadOnlyMemory<byte> picture,
        CancellationToken cancellationToken = default)
    {
        return WriteAsync(target, picture, replace: false, cancellationToken);
    }

    public Task<PictureWriteResult> ReplaceAsync(
        PictureTarget target,
        ReadOnlyMemory<byte> picture,
        CancellationToken cancellationToken = default)
    {
        return WriteAsync(target, picture, replace: true, cancellationToken);
    }

    private async Task<PictureWriteResult> WriteAsync(
        PictureTarget target,
        ReadOnlyMemory<byte> picture,
        bool replace,
        CancellationToken cancellationToken)
    {
        if (!locator.TryGetFullPath(target.SourceId, target.RelativePath, out string fullPath)
            || Path.GetDirectoryName(fullPath) is not { } folder
            || !Directory.Exists(folder))
        {
            logger.LogInformation(
                "The folder of {File} does not exist in the media folder; the picture is not written there",
                target.RelativePath);
            return PictureWriteResult.Unavailable;
        }

        string temporary = MediaFolderFiles.TemporaryPathIn(folder);
        try
        {
            RemoveStaleTemporaries(folder);
            List<string> same = SamePictures(folder, target.BaseName);
            List<string> aside = [];
            if (!replace)
            {
                if (same.Count > 0)
                {
                    bool already = same.Count == 1
                        && string.Equals(Path.GetFileName(same[0]), target.FileName, StringComparison.Ordinal)
                        && await MediaFolderFiles.HasContentAsync(same[0], picture, cancellationToken);
                    if (!already)
                    {
                        logger.LogInformation(
                            "{File} is not written: a picture of the name is in the folder and stays as it is",
                            target.RelativePath);
                    }

                    return already ? PictureWriteResult.AlreadyThere : PictureWriteResult.NameTaken;
                }
            }
            else
            {
                aside = [.. same.Concat((target.CompetingBaseNames ?? [])
                    .SelectMany(name => SamePictures(folder, name)))
                    .Distinct(StringComparer.Ordinal)];

                // The folder holds exactly this picture already: nothing to replace, nothing to keep.
                if (aside.Count == 1
                    && string.Equals(aside[0], fullPath, StringComparison.Ordinal)
                    && await MediaFolderFiles.HasContentAsync(fullPath, picture, cancellationToken))
                {
                    return PictureWriteResult.AlreadyThere;
                }

                // Every picture that is replaced or removed has a checked copy in the data folder first.
                if (!await archive.KeepAsync(target.SourceId, target.DirectoryPath, aside))
                {
                    return PictureWriteResult.BackupFailed;
                }
            }

            await MediaFolderFiles.WriteCheckedAsync(temporary, picture, cancellationToken);

            // Without replace, an existing file (also one created in the meantime) makes the move fail.
            File.Move(temporary, fullPath, overwrite: replace);
            if (!await MediaFolderFiles.HasContentAsync(fullPath, picture, cancellationToken))
            {
                logger.LogWarning("The picture {File} differs from what was written", target.RelativePath);
                return PictureWriteResult.Unavailable;
            }

            // Only once the new picture is in place; the pictures it replaces have checked copies in the data folder.
            List<string> changed = [target.RelativePath];
            foreach (string replaced in aside)
            {
                // The new picture itself, also under another spelling on a file system that ignores case.
                if (!string.Equals(replaced, fullPath, StringComparison.Ordinal)
                    && !await MediaFolderFiles.HasContentAsync(replaced, picture, cancellationToken))
                {
                    File.Delete(replaced);
                    changed.Add(target.RelativePathOf(Path.GetFileName(replaced)));
                }
            }

            return new PictureWriteResult(PictureWriteStatus.Written, changed);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogInformation(
                exception,
                "The picture {File} cannot be written into the media folder",
                target.RelativePath);
            TryDelete(temporary);
            return !replace && File.Exists(fullPath)
                ? PictureWriteResult.NameTaken
                : PictureWriteResult.Unavailable;
        }
    }

    /// <summary>
    /// The pictures of the folder with the base name, without regard to case and with any picture extension of the
    /// library, e.g. <c>cover.png</c> next to a new <c>cover.jpg</c>.
    /// </summary>
    private List<string> SamePictures(string folder, string baseName)
    {
        IReadOnlyList<string> extensions = librarySettings.Current.ImageExtensions;
        return [.. Directory.EnumerateFiles(folder)
            .Where(path =>
                string.Equals(Path.GetFileNameWithoutExtension(path), baseName, StringComparison.OrdinalIgnoreCase)
                && extensions.Contains(Path.GetExtension(path).TrimStart('.'), StringComparer.OrdinalIgnoreCase))
            .Order(StringComparer.Ordinal)];
    }

    /// <summary>
    /// Removes temporary files of WaveMP that an interrupted run left in the folder.
    /// </summary>
    private void RemoveStaleTemporaries(string folder)
    {
        foreach (string file in MediaFolderFiles.StaleTemporariesIn(folder, timeProvider.GetUtcNow()).ToList())
        {
            TryDelete(file);
        }
    }

    private void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(exception, "The unfinished picture {File} cannot be removed", path);
        }
    }
}
