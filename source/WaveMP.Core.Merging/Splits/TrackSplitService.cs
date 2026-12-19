using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WaveMP.Core.Merging.Files;
using WaveMP.Core.Metadata.Sources;
using WaveMP.Core.Organizing.Files;
using WaveMP.Core.Scanning.Options;
using WaveMP.Core.Scanning.Scans;
using WaveMP.Core.Scanning.Writers;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Merging.Splits;

/// <summary>
/// Plans with <see cref="TrackSplitPlans"/>. The split holds the <see cref="LibraryWriteLock"/> while it renames the
/// files and writes the database, so no scan reads or writes the folder meanwhile; if writing fails, the files get
/// their names back. Then it reads the folder again, which gives the new song its metadata from its files.
/// </summary>
internal sealed class TrackSplitService(
    ITrackMergeRepository repository,
    IMediaSourceCatalog sources,
    INoReplaceFileMover mover,
    ILibraryScanner scanner,
    LibraryWriteLock writeLock,
    IOptions<ScanOptions> scanOptions,
    TimeProvider timeProvider,
    ILogger<TrackSplitService> logger) : ITrackSplitService
{
    public Task<TrackSplitResult> PreviewAsync(
        TrackSplitRequest request,
        CancellationToken cancellationToken = default)
    {
        return PlanAsync(request, cancellationToken);
    }

    public async Task<TrackSplitResult> SplitAsync(
        TrackSplitRequest request,
        CancellationToken cancellationToken = default)
    {
        TrackSplitPreview preview;
        using (await writeLock.AcquireAsync(cancellationToken))
        {
            // Planned under the lock: a scan may have changed the files of the song until now.
            TrackSplitResult planned = await PlanAsync(request, cancellationToken);
            if (planned.Preview is not { } plan)
            {
                return planned;
            }

            if (!plan.Files.Any(file => file.Moves))
            {
                return TrackSplitResult.Failure(TrackSplitStatus.NeedsMedia);
            }

            if (sources.Find(plan.Song.SourceId) is not { } source || !Directory.Exists(source.RootPath))
            {
                return TrackSplitResult.Failure(TrackSplitStatus.SourceUnavailable);
            }

            var newTrackId = Guid.CreateVersion7(timeProvider.GetUtcNow());
            TrackSplitStatus status = await ApplyAsync(source.RootPath, plan, newTrackId, cancellationToken);
            if (status != TrackSplitStatus.Done)
            {
                return TrackSplitResult.Failure(status);
            }

            preview = plan with { NewTrackId = newTrackId };
        }

        logger.LogInformation(
            "Split {Count} files of the song {TrackId} into the new song {NewTrackId} ({BaseName})",
            preview.Files.Count(file => file.Moves),
            preview.Song.TrackId,
            preview.NewTrackId,
            preview.BaseName);
        await RefreshFolderAsync(preview.Song);
        return new TrackSplitResult(TrackSplitStatus.Done, preview);
    }

    private async Task<TrackSplitResult> PlanAsync(TrackSplitRequest request, CancellationToken cancellationToken)
    {
        if ((await repository.GetSongsAsync([request.TrackId], cancellationToken)).FirstOrDefault()
            is not { } song)
        {
            return TrackSplitResult.Failure(TrackSplitStatus.TrackNotFound);
        }

        Guid[] fileIds = [.. request.FileIds.Distinct()];
        if (TrackSplitPlans.Check(song, fileIds) is { } problem)
        {
            return TrackSplitResult.Failure(problem);
        }

        string? folder = FolderOf(song);
        string? proposed = null;
        foreach (string candidate in TrackSplitPlans.Candidates(song, fileIds))
        {
            if (TrackSplitPlans.IsValidName(song, candidate, scanOptions.Value.MaxPathBytes)
                && !await IsTakenAsync(song, folder, candidate, cancellationToken))
            {
                proposed = candidate;
                break;
            }
        }

        string? wanted = string.IsNullOrWhiteSpace(request.BaseName) ? proposed : request.BaseName.Trim();
        if (wanted is null || !TrackSplitPlans.IsValidName(song, wanted, scanOptions.Value.MaxPathBytes))
        {
            return TrackSplitResult.Failure(TrackSplitStatus.InvalidName);
        }

        if (wanted != proposed && await IsTakenAsync(song, folder, wanted, cancellationToken))
        {
            return TrackSplitResult.Failure(TrackSplitStatus.NameTaken);
        }

        return new TrackSplitResult(
            TrackSplitStatus.Done,
            TrackSplitPlans.Plan(song, fileIds, wanted, proposed ?? wanted));
    }

    /// <summary>
    /// The folder of the song on disk, or <c>null</c> if its media folder is not available.
    /// </summary>
    private string? FolderOf(TrackMergeSong song)
    {
        if (sources.Find(song.SourceId) is not { } source)
        {
            return null;
        }

        if (song.DirectoryPath.Length == 0)
        {
            return Directory.Exists(source.RootPath) ? source.RootPath : null;
        }

        return MediaPathGuard.TryResolve(source.RootPath, song.DirectoryPath, isTarget: false, out string path)
            && Directory.Exists(path)
                ? path
                : null;
    }

    /// <summary>
    /// Whether a file or song of the folder of the song has the base name, in the library or on disk.
    /// </summary>
    private async Task<bool> IsTakenAsync(
        TrackMergeSong song,
        string? folder,
        string baseName,
        CancellationToken cancellationToken)
    {
        if (await repository.IsBaseNameTakenAsync(song.SourceId, song.DirectoryPath, baseName, cancellationToken))
        {
            return true;
        }

        return folder is not null && Directory.EnumerateFileSystemEntries(folder)
            .Select(Path.GetFileName)
            .Any(name => string.Equals(SongPaths.BaseNameOf(name!), baseName, StringComparison.OrdinalIgnoreCase));
    }

    private async Task<TrackSplitStatus> ApplyAsync(
        string rootPath,
        TrackSplitPreview plan,
        Guid newTrackId,
        CancellationToken cancellationToken)
    {
        List<(TrackSplitPlannedFile File, string From, string To)> moves = [];
        foreach (TrackSplitPlannedFile file in plan.Files.Where(file => file.Moves))
        {
            if (!MediaPathGuard.TryResolve(rootPath, file.File.RelativePath, isTarget: false, out string from)
                || !MediaPathGuard.TryResolve(rootPath, file.NewRelativePath, isTarget: true, out string to))
            {
                return TrackSplitStatus.NotMovable;
            }

            if (!File.Exists(from))
            {
                // A file that is gone cannot become a song; the next scan removes it.
                return TrackSplitStatus.FileNotFound;
            }

            moves.Add((file, from, to));
        }

        FileMoveBatch batch = new(mover, logger);
        FileMoveStatus moved = batch.MoveAll(moves.Select(move => (move.From, move.To)));
        if (moved != FileMoveStatus.Moved)
        {
            return moved == FileMoveStatus.TargetExists ? TrackSplitStatus.NameTaken : TrackSplitStatus.NotMovable;
        }

        try
        {
            // Not canceled any more: the files have their new names, and the database follows them.
            await repository.SplitAsync(
                new TrackSplitChanges(
                    plan.Song.TrackId,
                    newTrackId,
                    plan.BaseName,
                    [.. moves.Select(move => new TrackFileRename(move.File.File.Id, move.File.NewRelativePath))],
                    timeProvider.GetUtcNow()),
                CancellationToken.None);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(
                exception,
                "The split of the song {TrackId} could not be saved; the files get their names back",
                plan.Song.TrackId);
            batch.Undo();
            throw;
        }

        return TrackSplitStatus.Done;
    }

    /// <summary>
    /// Reads the folder of the song again; if that fails, the next scan or the file watcher brings the library in
    /// line.
    /// </summary>
    private async Task RefreshFolderAsync(TrackMergeSong song)
    {
        try
        {
            await scanner.RefreshFoldersAsync(
                [new FolderRefresh(song.SourceId, song.DirectoryPath, [])],
                CancellationToken.None);
        }
        catch (Exception exception)
        {
            logger.LogWarning(
                exception,
                "The folder {Folder} could not be read again after a split; the next scan does it",
                song.DirectoryPath);
        }
    }
}
