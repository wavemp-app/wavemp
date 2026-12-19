using Microsoft.Extensions.Logging;
using WaveMP.Core.Metadata.Sources;
using WaveMP.Core.Scanning.Scans;
using WaveMP.Core.Scanning.Writers;
using WaveMP.Core.Trash.Files;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Trash.Deletions;

/// <summary>
/// Moves the files while holding the <see cref="LibraryWriteLock"/>, so no scan reads or writes the folder of the song
/// meanwhile, and removes the song in the same step when it goes as a whole. Then it reads the folder again like the
/// file watcher would: the files that are gone leave the library, a song that keeps files gets its audio and video
/// file from those left, and albums and artists without songs go.
/// </summary>
internal sealed class TrackDeletionService(
    ITrackDeletionRepository repository,
    IMediaSourceCatalog sources,
    IMediaFileTrash trash,
    ILibraryScanner scanner,
    LibraryWriteLock writeLock,
    ILogger<TrackDeletionService> logger) : ITrackDeletionService
{
    public async Task<TrackDeletionResult> PreviewAsync(
        Guid trackId,
        IReadOnlyCollection<Guid>? fileIds,
        CancellationToken cancellationToken = default)
    {
        if (await repository.GetAsync(trackId, cancellationToken) is not { } target)
        {
            return TrackDeletionResult.Failure(TrackDeletionStatus.TrackNotFound);
        }

        return TrackDeletionPlans.Plan(target, fileIds) is { } preview
            ? new TrackDeletionResult(TrackDeletionStatus.Done, preview)
            : TrackDeletionResult.Failure(TrackDeletionStatus.FileNotFound);
    }

    public async Task<TrackDeletionResult> DeleteAsync(
        Guid trackId,
        IReadOnlyCollection<Guid>? fileIds,
        CancellationToken cancellationToken = default)
    {
        TrackDeletionTarget target;
        TrackDeletionPreview preview;
        using (await writeLock.AcquireAsync(cancellationToken))
        {
            // Read under the lock: a scan may have changed the files of the song until now.
            if (await repository.GetAsync(trackId, cancellationToken) is not { } found)
            {
                return TrackDeletionResult.Failure(TrackDeletionStatus.TrackNotFound);
            }

            if (TrackDeletionPlans.Plan(found, fileIds) is not { } planned)
            {
                return TrackDeletionResult.Failure(TrackDeletionStatus.FileNotFound);
            }

            if (sources.Find(found.SourceId) is not { } source || !Directory.Exists(source.RootPath))
            {
                return TrackDeletionResult.Failure(TrackDeletionStatus.SourceUnavailable);
            }

            // A file that is gone from the disk already has nothing to move; reading the folder removes it.
            string[] present = [.. planned.Files
                .Select(file => file.RelativePath)
                .Where(path => TrashPaths.TryResolve(source.RootPath, path, out string fullPath)
                    && File.Exists(fullPath))];
            TrashMoveResult moved = await trash.MoveAsync(
                found.SourceId,
                present,
                TrashReason.Deleted,
                cancellationToken);
            if (!moved.IsMoved)
            {
                logger.LogWarning(
                    "The files of the song {TrackId} could not be moved into the trash: {Status}",
                    trackId,
                    moved.Status);
                return TrackDeletionResult.Failure(moved.Status == TrashMoveStatus.SourceUnavailable
                    ? TrackDeletionStatus.SourceUnavailable
                    : TrackDeletionStatus.Failed);
            }

            if (planned.DeletesSong)
            {
                await DeleteTrackAsync(trackId, moved.Files);
            }

            target = found;
            preview = planned;
        }

        logger.LogInformation(
            "Deleted {Count} files of the song {TrackId} ({Size} bytes); song removed: {DeletesSong}",
            preview.Files.Count,
            trackId,
            preview.TotalSize,
            preview.DeletesSong);
        await RefreshFolderAsync(target);
        return new TrackDeletionResult(TrackDeletionStatus.Done, preview);
    }

    /// <summary>
    /// Removes the song; if that fails, its files come back from the trash and the error is passed on.
    /// </summary>
    private async Task DeleteTrackAsync(Guid trackId, IReadOnlyList<TrashedFile> moved)
    {
        try
        {
            // Not canceled any more: the files are in the trash, and the song goes with them.
            await repository.DeleteTrackAsync(trackId, CancellationToken.None);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "The song {TrackId} could not be removed; its files are put back", trackId);
            await trash.PutBackAsync(moved, CancellationToken.None);
            throw;
        }
    }

    /// <summary>
    /// Reads the folder of the song again; if that fails, the next scan or the file watcher brings the library in line.
    /// </summary>
    private async Task RefreshFolderAsync(TrackDeletionTarget target)
    {
        try
        {
            await scanner.RefreshFolderAsync(target.SourceId, target.DirectoryPath, [], CancellationToken.None);
        }
        catch (Exception exception)
        {
            logger.LogWarning(
                exception,
                "The folder {Folder} could not be read again after deleting files; the next scan does it",
                target.DirectoryPath);
        }
    }
}
