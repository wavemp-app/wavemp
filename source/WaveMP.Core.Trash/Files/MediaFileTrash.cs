using Microsoft.Extensions.Logging;
using WaveMP.Core.Metadata.Sources;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Trash.Files;

internal sealed class MediaFileTrash(
    IMediaSourceCatalog sources,
    ITrashedFileRepository repository,
    TrashLock trashLock,
    TimeProvider timeProvider,
    ILogger<MediaFileTrash> logger) : IMediaFileTrash
{
    public async Task<TrashMoveResult> MoveAsync(
        Guid sourceId,
        IReadOnlyList<string> relativePaths,
        TrashReason reason,
        CancellationToken cancellationToken = default)
    {
        List<string> paths = [.. relativePaths.Distinct(StringComparer.Ordinal)];
        if (paths.Count == 0)
        {
            return new TrashMoveResult(TrashMoveStatus.Moved, []);
        }

        if (sources.Find(sourceId) is not { } source || !Directory.Exists(source.RootPath))
        {
            return TrashMoveResult.Failure(TrashMoveStatus.SourceUnavailable);
        }

        using IDisposable entered = await trashLock.EnterAsync(cancellationToken);
        string trashRoot = TrashFolder.PathIn(source.RootPath);
        if (TrashPaths.IsLink(trashRoot))
        {
            logger.LogWarning("The trash folder {Folder} is a link; no file is moved into it", trashRoot);
            return TrashMoveResult.Failure(TrashMoveStatus.Failed);
        }

        DateTimeOffset now = timeProvider.GetUtcNow();
        string moveName = TrashFolder.NewMoveName(now);
        List<Moved> moved = [];
        foreach (string path in paths)
        {
            TrashMoveStatus? failure = TryMove(source.RootPath, trashRoot, moveName, path, out Moved? done);
            if (failure is { } status)
            {
                PutBack(source.RootPath, trashRoot, moveName, moved);
                return TrashMoveResult.Failure(status);
            }

            moved.Add(done!);
        }

        List<TrashedFile> entries = [.. moved.Select(file => new TrashedFile
        {
            Id = Guid.CreateVersion7(now),
            SourceId = sourceId,
            OriginalPath = file.OriginalPath,
            TrashPath = TrashFolder.TrashPathOf(moveName, file.OriginalPath),
            Size = file.Size,
            Reason = reason,
            TrashedAt = now,
        })];
        try
        {
            // Not canceled any more: the files are moved, and their entries belong to them.
            await repository.AddAsync(entries, CancellationToken.None);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "The entries of the files moved into the trash cannot be saved");
            PutBack(source.RootPath, trashRoot, moveName, moved);
            return TrashMoveResult.Failure(TrashMoveStatus.Failed);
        }

        logger.LogInformation(
            "Moved {Count} files into the trash of {Source} ({Reason}): {Paths}",
            entries.Count,
            source.Name,
            reason,
            string.Join(", ", paths));
        return new TrashMoveResult(TrashMoveStatus.Moved, entries);
    }

    public async Task<int> PutBackAsync(
        IReadOnlyList<TrashedFile> files,
        CancellationToken cancellationToken = default)
    {
        if (files.Count == 0)
        {
            return 0;
        }

        using IDisposable entered = await trashLock.EnterAsync(cancellationToken);
        List<Guid> putBack = [];
        foreach (TrashedFile file in files)
        {
            if (sources.Find(file.SourceId) is not { } source)
            {
                continue;
            }

            string trashRoot = TrashFolder.PathIn(source.RootPath);
            if (!TrashPaths.TryResolve(trashRoot, file.TrashPath, out string trashFullPath)
                || !TrashPaths.TryResolve(source.RootPath, file.OriginalPath, out string fullPath)
                || File.Exists(fullPath))
            {
                continue;
            }

            try
            {
                File.Move(trashFullPath, fullPath, overwrite: false);
                putBack.Add(file.Id);
                TrashPaths.RemoveEmptyFolders(trashRoot, Path.GetDirectoryName(trashFullPath)!);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                logger.LogWarning(exception, "The file {Path} stays in the trash", file.OriginalPath);
            }
        }

        await repository.RemoveAsync(putBack, CancellationToken.None);
        return putBack.Count;
    }

    private TrashMoveStatus? TryMove(string root, string trashRoot, string moveName, string path, out Moved? moved)
    {
        moved = null;
        if (!TrashPaths.TryResolve(root, path, out string fullPath)
            || !TrashPaths.TryResolve(trashRoot, TrashFolder.TrashPathOf(moveName, path), out string target)
            || TrashFolder.IsInside(path))
        {
            logger.LogWarning("The path {Path} is not safe; nothing is moved into the trash", path);
            return TrashMoveStatus.Failed;
        }

        FileInfo file = new(fullPath);
        if (!file.Exists)
        {
            return TrashMoveStatus.FileMissing;
        }

        try
        {
            long size = file.Length;
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Move(fullPath, target, overwrite: false);
            moved = new Moved(path, fullPath, target, size);
            return null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(exception, "The file {Path} cannot be moved into the trash", path);
            TrashPaths.RemoveEmptyFolders(trashRoot, Path.GetDirectoryName(target)!);
            return File.Exists(fullPath) ? TrashMoveStatus.Failed : TrashMoveStatus.FileMissing;
        }
    }

    /// <summary>
    /// Puts files back that were moved into the trash; a file that cannot be put back stays in the trash, where the
    /// next clean-up records it.
    /// </summary>
    private void PutBack(string root, string trashRoot, string moveName, IReadOnlyList<Moved> moved)
    {
        foreach (Moved file in moved)
        {
            try
            {
                File.Move(file.TrashFullPath, file.FullPath, overwrite: false);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                logger.LogError(
                    exception,
                    "The file {Path} of {Root} stays in the trash folder {Folder}",
                    file.OriginalPath,
                    root,
                    moveName);
            }
        }

        foreach (Moved file in moved)
        {
            TrashPaths.RemoveEmptyFolders(trashRoot, Path.GetDirectoryName(file.TrashFullPath)!);
        }
    }

    private sealed record Moved(string OriginalPath, string FullPath, string TrashFullPath, long Size);
}
