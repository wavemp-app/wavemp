using Microsoft.Extensions.Logging;
using WaveMP.Core.Merging.Files;
using WaveMP.Core.Metadata.Sources;
using WaveMP.Core.Organizing.Files;
using WaveMP.Core.Scanning.Scans;
using WaveMP.Core.Scanning.Writers;
using WaveMP.Core.Trash.Files;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Merging.Merges;

/// <summary>
/// Plans with <see cref="TrackMergePlans"/>. The merge holds the <see cref="LibraryWriteLock"/> while it puts files
/// into the trash, moves files and writes the database, so no scan reads or writes the folders meanwhile; if a step
/// fails, the steps before are undone. Then it reads the folders of the songs again like the file watcher would, so
/// the merged song plays its files at once, and removes folders the merge left empty.
/// </summary>
internal sealed class TrackMergeService(
    ITrackMergeRepository repository,
    IMediaSourceCatalog sources,
    IMediaFileTrash trash,
    INoReplaceFileMover mover,
    ILibraryScanner scanner,
    LibraryWriteLock writeLock,
    ILogger<TrackMergeService> logger) : ITrackMergeService
{
    public async Task<TrackMergeResult> PreviewAsync(
        TrackMergeRequest request,
        CancellationToken cancellationToken = default)
    {
        TrackMergeResult result = await PlanAsync(request, cancellationToken);
        if (result.Preview is not { } preview)
        {
            return result;
        }

        if (sources.Find(preview.SourceId) is not { } source || !Directory.Exists(source.RootPath))
        {
            return TrackMergeResult.Failure(TrackMergeStatus.SourceUnavailable);
        }

        return IsNameTaken(source.RootPath, preview) ? TrackMergeResult.Failure(TrackMergeStatus.NameTaken) : result;
    }

    public async Task<TrackMergeResult> MergeAsync(
        TrackMergeRequest request,
        CancellationToken cancellationToken = default)
    {
        TrackMergePreview preview;
        string rootPath;
        using (await writeLock.AcquireAsync(cancellationToken))
        {
            // Planned under the lock: a scan may have changed the files of the songs until now.
            TrackMergeResult planned = await PlanAsync(request, cancellationToken);
            if (planned.Preview is not { } plan)
            {
                return planned;
            }

            if (sources.Find(plan.SourceId) is not { } source || !Directory.Exists(source.RootPath))
            {
                return TrackMergeResult.Failure(TrackMergeStatus.SourceUnavailable);
            }

            if (IsNameTaken(source.RootPath, plan))
            {
                return TrackMergeResult.Failure(TrackMergeStatus.NameTaken);
            }

            TrackMergeStatus status = await ApplyAsync(source.RootPath, plan, cancellationToken);
            if (status != TrackMergeStatus.Done)
            {
                return TrackMergeResult.Failure(status);
            }

            preview = plan;
            rootPath = source.RootPath;
        }

        logger.LogInformation(
            "Merged {Count} songs into the song {TrackId}: {Moved} files moved, {Trashed} put into the trash",
            preview.Songs.Count,
            preview.TrackId,
            preview.Files.Count(file => file.Action == TrackMergeFileAction.Move),
            preview.Files.Count(file => file.Action == TrackMergeFileAction.Trash));
        await RefreshFoldersAsync(rootPath, preview);
        return new TrackMergeResult(TrackMergeStatus.Done, preview);
    }

    private async Task<TrackMergeResult> PlanAsync(TrackMergeRequest request, CancellationToken cancellationToken)
    {
        Guid[] ids = [.. request.TrackIds.Distinct()];
        if (ids.Length < 2 || ids.Length > TrackMergePlans.MaxSongs)
        {
            return TrackMergeResult.Failure(TrackMergeStatus.Invalid);
        }

        IReadOnlyList<TrackMergeSong> songs = await repository.GetSongsAsync(ids, cancellationToken);
        return songs.Count == ids.Length
            ? TrackMergePlans.Plan(songs, request)
            : TrackMergeResult.Failure(TrackMergeStatus.TrackNotFound);
    }

    /// <summary>
    /// Whether a file on disk that is not part of the merge has a name a moved file would get. Files of the merge that
    /// move away or go into the trash free their names.
    /// </summary>
    private static bool IsNameTaken(string rootPath, TrackMergePreview preview)
    {
        HashSet<string> freed = new(
            preview.Files
                .Where(file => file.Action != TrackMergeFileAction.Keep)
                .Select(file => file.File.RelativePath),
            StringComparer.OrdinalIgnoreCase);
        return preview.Files
            .Where(file => file.Action == TrackMergeFileAction.Move && !freed.Contains(file.NewRelativePath!))
            .Any(file => !MediaPathGuard.TryResolve(rootPath, file.NewRelativePath!, isTarget: true, out string path)
                || File.Exists(path)
                || Directory.Exists(path));
    }

    /// <summary>
    /// Puts the files into the trash, moves the others and writes the database; undoes the steps before if one fails.
    /// </summary>
    private async Task<TrackMergeStatus> ApplyAsync(
        string rootPath,
        TrackMergePreview plan,
        CancellationToken cancellationToken)
    {
        List<(TrackMergePlannedFile File, string From, string To)> moves = [];
        foreach (TrackMergePlannedFile file in plan.Files.Where(file => file.Action == TrackMergeFileAction.Move))
        {
            if (!MediaPathGuard.TryResolve(rootPath, file.File.RelativePath, isTarget: false, out string from)
                || !MediaPathGuard.TryResolve(rootPath, file.NewRelativePath!, isTarget: true, out string to))
            {
                return TrackMergeStatus.NotMovable;
            }

            // A file that is gone from the disk has nothing to move; reading its folder removes it.
            if (File.Exists(from))
            {
                moves.Add((file, from, to));
            }
        }

        string[] trashed = [.. plan.Files
            .Where(file => file.Action == TrackMergeFileAction.Trash)
            .Select(file => file.File.RelativePath)
            .Where(path => MediaPathGuard.TryResolve(rootPath, path, isTarget: false, out string fullPath)
                && File.Exists(fullPath))];
        TrashMoveResult inTrash = trashed.Length == 0
            ? new TrashMoveResult(TrashMoveStatus.Moved, [])
            : await trash.MoveAsync(plan.SourceId, trashed, TrashReason.Merged, cancellationToken);
        if (!inTrash.IsMoved)
        {
            logger.LogWarning("The files of the merge could not be put into the trash: {Status}", inTrash.Status);
            return inTrash.Status == TrashMoveStatus.SourceUnavailable
                ? TrackMergeStatus.SourceUnavailable
                : TrackMergeStatus.NotMovable;
        }

        FileMoveBatch batch = new(mover, logger);
        FileMoveStatus moved = batch.MoveAll(moves.Select(move => (move.From, move.To)));
        if (moved != FileMoveStatus.Moved)
        {
            await trash.PutBackAsync(inTrash.Files, CancellationToken.None);
            return moved == FileMoveStatus.TargetExists ? TrackMergeStatus.NameTaken : TrackMergeStatus.NotMovable;
        }

        try
        {
            // Not canceled any more: the files are at their new places, and the database follows them.
            await repository.MergeAsync(ChangesOf(plan, moves.Select(move => move.File)), CancellationToken.None);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(
                exception,
                "The merge into the song {TrackId} could not be saved; it is undone",
                plan.TrackId);
            batch.Undo();
            await trash.PutBackAsync(inTrash.Files, CancellationToken.None);
            throw;
        }

        return TrackMergeStatus.Done;
    }

    private static TrackMergeChanges ChangesOf(TrackMergePreview plan, IEnumerable<TrackMergePlannedFile> moved)
    {
        TrackMergeSong target = plan.Songs[0];
        return new TrackMergeChanges(
            plan.TrackId,
            [.. plan.MergedSongs.Select(song => song.TrackId)],
            [.. moved.Select(file => new TrackFileRename(file.File.Id, file.NewRelativePath!))],
            [.. plan.Files.Where(file => file.Action == TrackMergeFileAction.Trash).Select(file => file.File.Id)],
            TrackOf(plan, plan.AudioFileId),
            TrackOf(plan, plan.VideoFileId),
            [.. plan.MergedSongs.Select(song => ReplacedFilesMove.ForSong(
                song.SourceId,
                song.DirectoryPath,
                song.BaseName,
                target.SourceId,
                plan.DirectoryPath,
                plan.BaseName))]);
    }

    private static Guid? TrackOf(TrackMergePreview plan, Guid? fileId)
    {
        return plan.Files.FirstOrDefault(file => file.File.Id == fileId)?.File.TrackId;
    }

    /// <summary>
    /// Reads the folders of the songs again and removes folders the merge left empty; if that fails, the next scan or
    /// the file watcher brings the library in line.
    /// </summary>
    private async Task RefreshFoldersAsync(string rootPath, TrackMergePreview plan)
    {
        string[] folders = [.. plan.Songs
            .Select(song => song.DirectoryPath)
            .Append(plan.DirectoryPath)
            .Distinct(StringComparer.Ordinal)];
        foreach (string folder in folders.Where(folder => folder != plan.DirectoryPath))
        {
            EmptyFolderCleaner.RemoveEmptyFolders(rootPath, folder);
        }

        try
        {
            await scanner.RefreshFoldersAsync(
                [.. folders.Select(folder => new FolderRefresh(plan.SourceId, folder, []))],
                CancellationToken.None);
        }
        catch (Exception exception)
        {
            logger.LogWarning(
                exception,
                "The folders of the songs merged into {TrackId} could not be read again; the next scan does it",
                plan.TrackId);
        }
    }
}
