using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WaveMP.Core.Imports.Files;
using WaveMP.Core.Imports.Folders;
using WaveMP.Core.Imports.Notifications;
using WaveMP.Core.Library.Options;
using WaveMP.Core.Metadata.Probes;
using WaveMP.Core.Metadata.Readers;
using WaveMP.Core.Metadata.Sources;
using WaveMP.Core.OnlineMetadata.Matches;
using WaveMP.Core.OnlineMetadata.Searches;
using WaveMP.Core.Organizing.Files;
using WaveMP.Core.Scanning.Discoveries;
using WaveMP.Core.Scanning.Options;
using WaveMP.Core.Scanning.Scans;
using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Settings.Services;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Imports.Pipelines;

internal sealed class ImportPipeline(
    IImportItemRepository repository,
    ImportStaging staging,
    ImportFolder folder,
    IImportFolderSettingsService folderSettings,
    IMediaMetadataReader reader,
    IMediaProber prober,
    ILibrarySettingsService librarySettings,
    IOrganizingSettingsService organizingSettings,
    IMediaSourceCatalog sources,
    IMediaWriteProbe writeProbe,
    INoReplaceFileMover mover,
    ILibraryScanner scanner,
    IOnlineMetadataSearchService search,
    IImportNotifier notifier,
    IOptions<ScanOptions> scanOptions,
    IOptions<LibraryCheckOptions> checkOptions,
    TimeProvider timeProvider,
    ILogger<ImportPipeline> logger) : IImportPipeline
{
    public async Task ProcessAsync(Guid id, CancellationToken cancellationToken = default)
    {
        if (await repository.FindAsync(id, cancellationToken) is not { } item
            || item.Status is not (ImportStatus.Queued or ImportStatus.Processing))
        {
            return;
        }

        try
        {
            if (IsMovedAlready(item))
            {
                logger.LogInformation("Import {ImportId} goes on after its file was moved", item.Id);
            }
            else if (!await PlaceAsync(item, cancellationToken))
            {
                return;
            }

            await AddToLibraryAsync(item, cancellationToken);
            await LookUpAsync(item, cancellationToken);
            item.Status = ImportStatus.Imported;
            item.Stage = null;
            item.CompletedAt = timeProvider.GetUtcNow();
            await SaveAsync(item, cancellationToken);
            logger.LogInformation(
                "Imported {FileName} as {TargetPath} (import {ImportId})",
                item.FileName,
                item.TargetPath,
                item.Id);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Shutting down: the import stays at its step and goes on after the next start.
            throw;
        }
        catch (ProbeUnavailableException)
        {
            // Not the fault of the file: it waits until ffprobe can be started again.
            item.Status = ImportStatus.Queued;
            item.Stage = null;
            await SaveAsync(item, CancellationToken.None);
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Import {ImportId} of {FileName} failed", item.Id, item.FileName);
            await EndAsync(item, ImportStatus.Failed, ImportErrorCode.Unexpected, CancellationToken.None);
        }
    }

    /// <summary>
    /// Whether an interrupted import already moved its file into the library: its file is gone from the staging folder
    /// or the import folder and is at its place.
    /// </summary>
    private bool IsMovedAlready(ImportItem item)
    {
        return item is { Status: ImportStatus.Processing, Stage: >= ImportStage.Moving, TargetPath: not null }
            && item.SourceId is { } sourceId
            && LengthOf(item) is null
            && sources.Find(sourceId) is { } source
            && MediaPathGuard.TryResolve(source.RootPath, item.TargetPath, isTarget: false, out string fullPath)
            && File.Exists(fullPath);
    }

    /// <summary>
    /// Checks the file, places it and moves it into its media source. Returns <c>false</c> if the import ended.
    /// </summary>
    private async Task<bool> PlaceAsync(ImportItem item, CancellationToken cancellationToken)
    {
        item.Status = ImportStatus.Processing;
        item.Stage = ImportStage.Checking;
        await SaveAsync(item, cancellationToken);

        string stagedPath = PathOf(item);
        long? length = LengthOf(item);
        if (length is null)
        {
            return await EndAsync(item, ImportStatus.Failed, ImportErrorCode.FileMissing, cancellationToken);
        }

        if (length != item.Size)
        {
            // A file of the import folder that changed since it was taken is still being copied: it stays where it is,
            // and the watcher takes it again once it is complete.
            return await EndAsync(
                item,
                ImportStatus.Failed,
                ImportErrorCode.Incomplete,
                cancellationToken,
                keepFile: item.Origin == ImportOrigin.Folder);
        }

        LibrarySettings library = await librarySettings.GetAsync(cancellationToken);
        if (new MediaKindClassifier(library).Classify(item.FileName) is not ({ } kind and
            (MediaFileKind.Audio or MediaFileKind.Video)))
        {
            return await EndAsync(item, ImportStatus.Rejected, ImportErrorCode.UnsupportedFormat, cancellationToken);
        }

        item.Kind = kind;
        MediaFileMetadata metadata = await reader.ReadAsync(stagedPath, kind, cancellationToken);
        if (Check(metadata, kind) is { } rejection)
        {
            return await EndAsync(item, ImportStatus.Rejected, rejection, cancellationToken);
        }

        if (CheckDecoded(await prober.DecodeStartAsync(stagedPath, cancellationToken), kind) is { } undecodable)
        {
            return await EndAsync(item, ImportStatus.Rejected, undecodable, cancellationToken);
        }

        item.Stage = ImportStage.ReadingTags;
        await SaveAsync(item, cancellationToken);
        if (TargetSource() is not { } source)
        {
            return await EndAsync(item, ImportStatus.Failed, ImportErrorCode.NoMediaSource, cancellationToken);
        }

        switch (writeProbe.Probe(source.RootPath))
        {
            case MediaFolderState.Missing:
                return await EndAsync(item, ImportStatus.Failed, ImportErrorCode.NoMediaSource, cancellationToken);
            case MediaFolderState.ReadOnly:
                return await EndAsync(
                    item,
                    ImportStatus.Failed,
                    ImportErrorCode.MediaSourceNotWritable,
                    cancellationToken);
        }

        OrganizingSettings organizing = await organizingSettings.GetAsync(cancellationToken);
        if (ImportTargets.PathOf(
                organizing.LayoutTemplate,
                metadata.Tags,
                item.FileName,
                scanOptions.Value.MaxPathBytes) is not { } targetPath
            || !MediaPathGuard.TryResolve(source.RootPath, targetPath, isTarget: true, out string fullPath))
        {
            return await EndAsync(item, ImportStatus.Rejected, ImportErrorCode.InvalidTarget, cancellationToken);
        }

        item.SourceId = source.Id;
        item.TargetPath = targetPath;
        item.Stage = ImportStage.DetectingDuplicates;
        await SaveAsync(item, cancellationToken);
        if (ImportTargets.KeysOf(metadata.Tags, item.FileName) is { } keys && metadata.Duration is { } duration)
        {
            item.DuplicateTrackId = await repository.FindSimilarTrackAsync(
                keys.Artist,
                keys.Title,
                duration,
                checkOptions.Value.DuplicateDurationTolerance,
                cancellationToken);
        }

        if (await IsSkippedDuplicateAsync(item, kind, cancellationToken))
        {
            return await EndAsync(item, ImportStatus.Rejected, ImportErrorCode.Duplicate, cancellationToken);
        }

        item.Stage = ImportStage.Moving;
        await SaveAsync(item, cancellationToken);
        if (File.Exists(fullPath))
        {
            return await EndAsync(item, ImportStatus.Rejected, ImportErrorCode.AlreadyExists, cancellationToken);
        }

        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        FileMoveResult moved = mover.Move(stagedPath, fullPath);
        if (moved.Status == FileMoveStatus.Moved && item is { Origin: ImportOrigin.Folder, OriginPath: { } originPath })
        {
            // A dropped album leaves no empty folders behind in the import folder.
            folder.RemoveEmptyFolders(originPath);
        }

        return moved.Status switch
        {
            FileMoveStatus.Moved => true,
            FileMoveStatus.TargetExists => await EndAsync(
                item,
                ImportStatus.Rejected,
                ImportErrorCode.AlreadyExists,
                cancellationToken),
            FileMoveStatus.SourceMissing => await EndAsync(
                item,
                ImportStatus.Failed,
                ImportErrorCode.FileMissing,
                cancellationToken),
            _ => throw new IOException($"The file could not be moved (error {moved.ErrorNumber}).")
        };
    }

    /// <summary>
    /// Why a file is not taken: protected, unreadable or without audio and video; <c>null</c> if it is fine.
    /// </summary>
    internal static ImportErrorCode? Check(MediaFileMetadata metadata, MediaFileKind kind)
    {
        if (metadata.IsProtected)
        {
            return ImportErrorCode.Protected;
        }

        if (metadata.Issue is MediaFileIssue.Unreadable or MediaFileIssue.ProbeFailed)
        {
            return ImportErrorCode.Unreadable;
        }

        bool hasStream = kind == MediaFileKind.Audio
            ? metadata.Codec is not null
            : metadata.Codec is not null || metadata.AudioCodec is not null;
        return hasStream ? null : ImportErrorCode.UnsupportedFormat;
    }

    /// <summary>
    /// Whether the start of a file that passed <see cref="Check"/> can be decoded: an audio file needs decoded sound,
    /// a video file decoded pictures or sound. ffprobe reports a stream for some damaged files, such as random bytes
    /// named <c>.flac</c>, of which not a single frame can be decoded; they are unreadable like the files ffprobe
    /// cannot read at all. <c>null</c> if the file is fine.
    /// </summary>
    internal static ImportErrorCode? CheckDecoded(DecodedFrames? frames, MediaFileKind kind)
    {
        bool decoded = frames is not null
            && (kind == MediaFileKind.Audio ? frames.Audio > 0 : frames.Audio > 0 || frames.Video > 0);
        return decoded ? null : ImportErrorCode.Unreadable;
    }

    /// <summary>
    /// Whether a file of the import folder is skipped as a duplicate: its settings say so and the similar song already
    /// has a file of this kind (the video of a song that only has audio is no duplicate).
    /// </summary>
    private async Task<bool> IsSkippedDuplicateAsync(
        ImportItem item,
        MediaFileKind kind,
        CancellationToken cancellationToken)
    {
        return item is { Origin: ImportOrigin.Folder, DuplicateTrackId: { } duplicate }
            && (await folderSettings.GetAsync(cancellationToken)).DuplicateHandling == ImportDuplicateHandling.Skip
            && await repository.TrackHasFileOfKindAsync(duplicate, kind, cancellationToken);
    }

    /// <summary>
    /// Where the file of an import is until it is moved: in the staging folder or in the import folder.
    /// </summary>
    private string PathOf(ImportItem item)
    {
        return item is { Origin: ImportOrigin.Folder, OriginPath: { } originPath }
            ? folder.FullPathOf(originPath)
            : staging.PathOf(item);
    }

    /// <summary>
    /// The size of the file of an import where it is until it is moved, or <c>null</c> if it is gone.
    /// </summary>
    private long? LengthOf(ImportItem item)
    {
        FileInfo file = new(PathOf(item));
        return file.Exists ? file.Length : null;
    }

    /// <summary>
    /// The media source new files go to: the first source while it is active, otherwise the first active source by
    /// name.
    /// </summary>
    private MediaSourceInfo? TargetSource()
    {
        return sources.Find(MediaSource.DefaultId) is { IsActive: true } first
            ? first
            : sources.Sources.FirstOrDefault(source => source.IsActive);
    }

    private async Task AddToLibraryAsync(ImportItem item, CancellationToken cancellationToken)
    {
        item.Status = ImportStatus.Processing;
        item.Stage = ImportStage.AddingToLibrary;
        await SaveAsync(item, cancellationToken);
        Guid sourceId = item.SourceId!.Value;
        string targetPath = item.TargetPath!;
        int separator = targetPath.LastIndexOf('/');
        string directory = separator < 0 ? string.Empty : targetPath[..separator];
        await scanner.RefreshFolderAsync(sourceId, directory, [targetPath], cancellationToken);
        item.TrackId = await repository.FindTrackOfFileAsync(sourceId, targetPath, cancellationToken);
        if (item.TrackId is null)
        {
            logger.LogWarning(
                "The library has no song for the imported file {TargetPath} (import {ImportId})",
                targetPath,
                item.Id);
        }

        if (item.DuplicateTrackId == item.TrackId)
        {
            // The file joined the files of that song (e.g. the video of a song with audio): no duplicate.
            item.DuplicateTrackId = null;
        }
    }

    private async Task LookUpAsync(ImportItem item, CancellationToken cancellationToken)
    {
        item.Stage = ImportStage.LookingUpMetadata;
        await SaveAsync(item, cancellationToken);
        if (item.TrackId is not { } trackId)
        {
            item.LookupStatus = ImportLookupStatus.Skipped;
            return;
        }

        try
        {
            TrackSearchResult result = await search.SearchTrackAsync(trackId, cancellationToken);
            TrackMatch? best = result.Matches.FirstOrDefault();
            item.LookupStatus = result.Status switch
            {
                OnlineSearchStatus.Searched when best is not null => ImportLookupStatus.Matched,
                OnlineSearchStatus.Searched => ImportLookupStatus.NoMatch,
                OnlineSearchStatus.Disabled => ImportLookupStatus.Skipped,
                _ => ImportLookupStatus.Failed,
            };
            if (item.LookupStatus == ImportLookupStatus.Matched)
            {
                item.LookupScore = best!.Agreement;
                item.LookupRecordingId = best.RecordingId;
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // The lookup is a help for the review; the file is in the library anyway.
            logger.LogWarning(exception, "The online lookup of import {ImportId} failed", item.Id);
            item.LookupStatus = ImportLookupStatus.Failed;
        }
    }

    /// <summary>
    /// Ends an import that was rejected or failed: its staged file is deleted, a file of the import folder goes into
    /// <c>_failed</c> with a text file that names the reason (or stays where it is with <paramref name="keepFile"/>).
    /// Returns <c>false</c>.
    /// </summary>
    private async Task<bool> EndAsync(
        ImportItem item,
        ImportStatus status,
        ImportErrorCode code,
        CancellationToken cancellationToken,
        bool keepFile = false)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();
        if (item.Origin == ImportOrigin.Folder)
        {
            if (!keepFile)
            {
                item.FailedPath = folder.MoveToFailed(item, code, now);
            }
        }
        else
        {
            try
            {
                staging.Delete(item);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                logger.LogWarning(exception, "The staged file of import {ImportId} cannot be deleted", item.Id);
            }
        }

        item.Status = status;
        item.ErrorCode = code;
        item.CompletedAt = now;
        await SaveAsync(item, cancellationToken);
        logger.LogInformation(
            "Import {ImportId} of {FileName} ended as {Status}: {ErrorCode}",
            item.Id,
            item.FileName,
            status,
            code);
        return false;
    }

    private async Task SaveAsync(ImportItem item, CancellationToken cancellationToken)
    {
        item.UpdatedAt = timeProvider.GetUtcNow();
        await repository.UpdateAsync(item, cancellationToken);
        try
        {
            await notifier.ImportChangedAsync(item, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(exception, "The change of import {ImportId} could not be sent", item.Id);
        }
    }
}
