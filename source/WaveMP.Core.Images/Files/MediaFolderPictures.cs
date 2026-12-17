using Microsoft.Extensions.Logging;
using WaveMP.Core.Metadata.Files;
using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Settings.Snapshots;
using WaveMP.Core.Trash.Files;
using WaveMP.Data.Entities;

namespace WaveMP.Core.Images.Files;

internal sealed class MediaFolderPictures(
    IMediaFileLocator locator,
    ISettingsSnapshot<LibrarySettings> librarySettings,
    IReplacedPictureArchive archive,
    IMediaFileTrash trash,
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
        IReadOnlyList<TrashedFile> trashed = [];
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

            // The pictures the new one replaces go into the trash before it takes their place, also a picture of the
            // same name; one with the content of the new picture stays (it is the new picture already).
            List<string> replaced = [];
            foreach (string path in aside)
            {
                if (!await MediaFolderFiles.HasContentAsync(path, picture, cancellationToken))
                {
                    replaced.Add(target.RelativePathOf(Path.GetFileName(path)));
                }
            }

            if (replaced.Count > 0)
            {
                TrashMoveResult moved = await trash.MoveAsync(
                    target.SourceId,
                    replaced,
                    TrashReason.Replaced,
                    cancellationToken);
                if (!moved.IsMoved)
                {
                    logger.LogInformation(
                        "The pictures {Files} cannot be moved into the trash ({Status}); {File} is not written",
                        string.Join(", ", replaced),
                        moved.Status,
                        target.RelativePath);
                    TryDelete(temporary);
                    return PictureWriteResult.Unavailable;
                }

                trashed = moved.Files;
            }

            // Without replace, an existing file (also one created in the meantime) makes the move fail.
            File.Move(temporary, fullPath, overwrite: replace);
            if (!await MediaFolderFiles.HasContentAsync(fullPath, picture, CancellationToken.None))
            {
                logger.LogWarning("The picture {File} differs from what was written", target.RelativePath);
                await PutBackAsync(fullPath, trashed);
                return PictureWriteResult.Unavailable;
            }

            return new PictureWriteResult(
                PictureWriteStatus.Written,
                [target.RelativePath, .. replaced.Where(path => path != target.RelativePath)]);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogInformation(
                exception,
                "The picture {File} cannot be written into the media folder",
                target.RelativePath);
            TryDelete(temporary);
            await PutBackAsync(null, trashed);
            return !replace && File.Exists(fullPath)
                ? PictureWriteResult.NameTaken
                : PictureWriteResult.Unavailable;
        }
    }

    /// <summary>
    /// After the new picture failed: removes what it left at its place, if pictures went into the trash for it, and
    /// puts these back. A picture that cannot be put back stays in the trash, where the admin can restore it.
    /// </summary>
    private async Task PutBackAsync(string? written, IReadOnlyList<TrashedFile> trashed)
    {
        if (trashed.Count == 0)
        {
            return;
        }

        if (written is not null)
        {
            TryDelete(written);
        }

        await trash.PutBackAsync(trashed, CancellationToken.None);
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
