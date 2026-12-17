using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WaveMP.Core.Lyrics.Options;
using WaveMP.Core.Metadata.Files;
using WaveMP.Core.Trash.Files;
using WaveMP.Data.Entities;

namespace WaveMP.Core.Lyrics.Files;

/// <summary>
/// Lyrics files of the media sources, found through <see cref="IMediaFileLocator"/>, so a path never leaves the folder
/// of its source. A lyrics file that is replaced goes into the trash of its media folder, never deleted.
/// </summary>
internal sealed class LyricsFileStore(
    IMediaFileLocator locator,
    ILyricsFileArchive archive,
    IMediaFileTrash trash,
    IOptions<LyricsOptions> options,
    TimeProvider timeProvider,
    ILogger<LyricsFileStore> logger) : ILyricsFileStore
{
    public async Task<string?> ReadAsync(
        Guid sourceId,
        string relativePath,
        CancellationToken cancellationToken = default)
    {
        return await ReadContentAsync(sourceId, relativePath, cancellationToken) is { } content
            ? LyricsText.Decode(content)
            : null;
    }

    public async Task<byte[]?> ReadContentAsync(
        Guid sourceId,
        string relativePath,
        CancellationToken cancellationToken = default)
    {
        if (!locator.TryGetFullPath(sourceId, relativePath, out string path))
        {
            return null;
        }

        try
        {
            FileInfo file = new(path);
            if (!file.Exists || file.Length > options.Value.MaxFileBytes)
            {
                return null;
            }

            return await File.ReadAllBytesAsync(path, cancellationToken);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(exception, "The lyrics file {File} cannot be read", relativePath);
            return null;
        }
    }

    public async Task<LyricsFileWriteStatus> CreateAsync(
        Guid sourceId,
        string relativePath,
        ReadOnlyMemory<byte> content,
        CancellationToken cancellationToken = default)
    {
        if (FolderOf(sourceId, relativePath) is not { } target)
        {
            return LyricsFileWriteStatus.NotWritable;
        }

        (string path, string folder) = target;

        if (File.Exists(path))
        {
            return LyricsFileWriteStatus.Exists;
        }

        string temporary = MediaFolderFiles.TemporaryPathIn(folder);
        try
        {
            RemoveStaleTemporaries(folder);
            await MediaFolderFiles.WriteCheckedAsync(temporary, content, cancellationToken);

            // Without overwrite, a file of the name created in the meantime makes the move fail and stays as it is.
            File.Move(temporary, path, overwrite: false);
            return LyricsFileWriteStatus.Created;
        }
        catch (Exception exception)
        {
            // No half written file stays behind.
            TryDelete(temporary);
            if (exception is not (IOException or UnauthorizedAccessException))
            {
                throw;
            }

            if (File.Exists(path))
            {
                return LyricsFileWriteStatus.Exists;
            }

            logger.LogInformation(exception, "The lyrics file {File} cannot be created", relativePath);
            return LyricsFileWriteStatus.NotWritable;
        }
    }

    public async Task<LyricsFileWriteStatus> ReplaceAsync(
        Guid sourceId,
        string relativePath,
        ReadOnlyMemory<byte> content,
        CancellationToken cancellationToken = default)
    {
        if (FolderOf(sourceId, relativePath) is not { } target)
        {
            return LyricsFileWriteStatus.NotWritable;
        }

        (string path, string folder) = target;

        if (!File.Exists(path))
        {
            LyricsFileWriteStatus created = await CreateAsync(sourceId, relativePath, content, cancellationToken);
            if (created != LyricsFileWriteStatus.Exists)
            {
                return created;
            }
        }

        string temporary = MediaFolderFiles.TemporaryPathIn(folder);
        IReadOnlyList<TrashedFile> trashed = [];
        try
        {
            byte[] old = await File.ReadAllBytesAsync(path, cancellationToken);
            if (old.AsSpan().SequenceEqual(content.Span))
            {
                // The file holds exactly these lyrics already: nothing to replace, nothing to keep.
                return LyricsFileWriteStatus.Created;
            }

            // The new file is complete next to the old one before anything is kept: a read-only folder keeps no copy.
            RemoveStaleTemporaries(folder);
            await MediaFolderFiles.WriteCheckedAsync(temporary, content, cancellationToken);

            // The file that is replaced has a checked copy in the data folder first.
            if (await archive.KeepAsync(sourceId, DirectoryOf(relativePath), path) is null)
            {
                TryDelete(temporary);
                return LyricsFileWriteStatus.BackupFailed;
            }

            // The file must still be the one that was kept; a change in the meantime is not replaced.
            if (!await MediaFolderFiles.HasContentAsync(path, old, CancellationToken.None))
            {
                logger.LogWarning(
                    "The lyrics file {File} changed while it was kept; it is not replaced",
                    relativePath);
                TryDelete(temporary);
                return LyricsFileWriteStatus.BackupFailed;
            }

            // The replaced file goes into the trash before the new one takes its place.
            TrashMoveResult moved = await trash.MoveAsync(
                sourceId,
                [relativePath],
                TrashReason.Replaced,
                cancellationToken);
            if (!moved.IsMoved)
            {
                logger.LogInformation(
                    "The lyrics file {File} cannot be moved into the trash ({Status}); it is not replaced",
                    relativePath,
                    moved.Status);
                TryDelete(temporary);
                return LyricsFileWriteStatus.NotWritable;
            }

            trashed = moved.Files;

            // Without overwrite, a file created at the path in the meantime makes the move fail and stays.
            File.Move(temporary, path, overwrite: false);
            if (!await MediaFolderFiles.HasContentAsync(path, content, CancellationToken.None))
            {
                logger.LogWarning("The lyrics file {File} differs from what was written", relativePath);
                TryDelete(path);
                await trash.PutBackAsync(trashed, CancellationToken.None);
                return LyricsFileWriteStatus.NotWritable;
            }

            return LyricsFileWriteStatus.Created;
        }
        catch (Exception exception)
        {
            TryDelete(temporary);
            if (trashed.Count > 0)
            {
                // The replaced file goes back where it was, unless another file took its place in the meantime.
                await trash.PutBackAsync(trashed, CancellationToken.None);
            }

            if (exception is not (IOException or UnauthorizedAccessException))
            {
                throw;
            }

            logger.LogInformation(exception, "The lyrics file {File} cannot be written", relativePath);
            return LyricsFileWriteStatus.NotWritable;
        }
    }

    /// <summary>
    /// The full path of the file and its folder, or <c>null</c> if the path leaves its source or the folder is gone.
    /// </summary>
    private (string Path, string Folder)? FolderOf(Guid sourceId, string relativePath)
    {
        if (!locator.TryGetFullPath(sourceId, relativePath, out string path)
            || Path.GetDirectoryName(path) is not { } folder
            || !Directory.Exists(folder))
        {
            logger.LogInformation(
                "The folder of {File} does not exist in the media folder; the lyrics are not written there",
                relativePath);
            return null;
        }

        return (path, folder);
    }

    private static string DirectoryOf(string relativePath)
    {
        int separator = relativePath.LastIndexOf('/');
        return separator < 0 ? string.Empty : relativePath[..separator];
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
            logger.LogWarning(exception, "The unfinished lyrics file {File} cannot be removed", path);
        }
    }
}
