using System.Globalization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WaveMP.Core.CdRips.Encodings;
using WaveMP.Core.CdRips.Files;
using WaveMP.Core.CdRips.Lookups;
using WaveMP.Core.CdRips.Metadata;
using WaveMP.Core.CdRips.Options;
using WaveMP.Core.CdRips.Queues;
using WaveMP.Core.Images.Covers;
using WaveMP.Core.Imports.Files;
using WaveMP.Core.Imports.Notifications;
using WaveMP.Core.Imports.Queues;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.CdRips.Processing;

internal sealed class CdRipProcessor(
    ICdRipRepository repository,
    IImportItemRepository imports,
    CdRipFiles files,
    CdRipLocks locks,
    ImportStaging staging,
    ImportSignal importSignal,
    IImportNotifier notifier,
    IDiscLookup lookup,
    IFlacEncoder encoder,
    ILibraryCoverService covers,
    IOptions<CdRipOptions> options,
    TimeProvider timeProvider,
    ILogger<CdRipProcessor> logger) : ICdRipProcessor
{
    private static readonly CdRipStatus[] _uploading = [CdRipStatus.Uploading];
    private static readonly CdRipStatus[] _finished = [CdRipStatus.Completed, CdRipStatus.Failed];
    private static readonly CdRipStatus[] _interrupted = [CdRipStatus.Processing];
    private static readonly CdRipStatus[] _waiting = [CdRipStatus.Queued];
    private static readonly CdRipStatus[] _importing = [CdRipStatus.Importing];

    public async Task CleanUpAsync(CancellationToken cancellationToken = default)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();
        foreach (CdRip rip in await repository.ListUnchangedSinceAsync(
                     _uploading,
                     now - options.Value.UploadTimeout,
                     cancellationToken))
        {
            files.DeleteFolder(rip.Id);
            rip.Status = CdRipStatus.Failed;
            rip.ErrorCode = CdRipErrorCode.UploadExpired;
            rip.UpdatedAt = now;
            rip.CompletedAt = now;
            await repository.UpdateAsync(rip, cancellationToken);
            logger.LogInformation("Rip {RipId} expired before all tracks were there", rip.Id);
        }

        foreach (CdRip rip in await repository.ListUnchangedSinceAsync(
                     _finished,
                     now - options.Value.Retention,
                     cancellationToken))
        {
            files.DeleteFolder(rip.Id);
            await repository.RemoveAsync(rip.Id, cancellationToken);
        }
    }

    public async Task<bool> ProcessNextAsync(CancellationToken cancellationToken = default)
    {
        CdRip? next = (await repository.ListByStatusAsync(_interrupted, 1, cancellationToken)).FirstOrDefault()
            ?? (await repository.ListByStatusAsync(_waiting, 1, cancellationToken)).FirstOrDefault();
        if (next is null)
        {
            return false;
        }

        await ProcessAsync(next.Id, cancellationToken);
        return true;
    }

    public async Task ProcessAsync(Guid id, CancellationToken cancellationToken = default)
    {
        CdRip? rip;
        using (await locks.EnterAsync(id, cancellationToken))
        {
            rip = await repository.FindAsync(id, cancellationToken);
            if (rip is null || rip.Status is not (CdRipStatus.Queued or CdRipStatus.Processing))
            {
                return;
            }

            rip.Status = CdRipStatus.Processing;
            rip.Stage = CdRipStage.LookingUp;
            await SaveAsync(rip, cancellationToken);
        }

        try
        {
            await RunAsync(rip, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Shutting down: the rip stays at its step and goes on after the next start.
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Rip {RipId} failed", rip.Id);
            await FailAsync(rip, CdRipErrorCode.Unexpected, CancellationToken.None);
        }
    }

    public async Task<bool> FinishImportedAsync(CancellationToken cancellationToken = default)
    {
        bool waiting = false;
        foreach (CdRip rip in await repository.ListByStatusAsync(_importing, int.MaxValue, cancellationToken))
        {
            try
            {
                waiting |= !await TryFinishAsync(rip, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogError(exception, "Rip {RipId} could not be finished", rip.Id);
                await FailAsync(rip, CdRipErrorCode.Unexpected, CancellationToken.None);
            }
        }

        return waiting;
    }

    /// <summary>
    /// Looks the disc up, encodes each track that is not in the import pipeline yet and hands it over.
    /// </summary>
    private async Task RunAsync(CdRip rip, CancellationToken cancellationToken)
    {
        List<(CdRipTrack Track, ImportItem? Import)> pending = [];
        foreach (CdRipTrack track in rip.Tracks)
        {
            ImportItem? import = track.ImportId is { } importId
                ? await imports.FindAsync(importId, cancellationToken)
                : null;
            if (import is not null && import.Status != ImportStatus.Uploading)
            {
                continue;
            }

            if (!File.Exists(files.WavePathOf(rip.Id, track.Number)))
            {
                logger.LogWarning("The WAV file of track {Number} of rip {RipId} is gone", track.Number, rip.Id);
                await FailAsync(rip, CdRipErrorCode.TrackMissing, cancellationToken);
                return;
            }

            pending.Add((track, import));
        }

        DiscLookupResult found = await lookup.LookUpAsync(rip, cancellationToken);
        rip.LookupStatus = found.Status;
        rip.MetadataSource = found.Source;
        rip.ReleaseId = found.Metadata.ReleaseId;
        rip.AlbumTitle = found.Metadata.Album;
        rip.AlbumArtist = found.Metadata.AlbumArtist?.Text;
        rip.CoverStatus = found.CoverStatus;
        if (found.Cover is { } cover)
        {
            await File.WriteAllBytesAsync(files.CoverPathOf(rip.Id), cover, cancellationToken);
        }

        rip.Stage = CdRipStage.Encoding;
        await SaveAsync(rip, cancellationToken);
        foreach ((CdRipTrack track, ImportItem? import) in pending)
        {
            if (!await HandOverAsync(rip, track, import, found.Metadata, cancellationToken))
            {
                return;
            }
        }

        rip.Status = CdRipStatus.Importing;
        rip.Stage = null;
        await SaveAsync(rip, cancellationToken);
        logger.LogInformation("The tracks of rip {RipId} are in the import pipeline", rip.Id);
    }

    /// <summary>
    /// Encodes a track to FLAC with its tags and hands it to the import pipeline: its import is written first (still
    /// uploading, so the pipeline does not take it yet), then the file goes into the staging folder and the import
    /// waits for the pipeline. Returns <c>false</c> if the rip stopped.
    /// </summary>
    private async Task<bool> HandOverAsync(
        CdRip rip,
        CdRipTrack track,
        ImportItem? import,
        DiscMetadata metadata,
        CancellationToken cancellationToken)
    {
        DiscTrackMetadata tags = metadata.TrackOf(track.Number);
        string wave = files.WavePathOf(rip.Id, track.Number);
        string flac = files.FlacPathOf(rip.Id, track.Number);
        FlacEncodeStatus encoded = await encoder.EncodeAsync(
            wave,
            flac,
            new FlacTags(metadata, tags, track.Number - rip.FirstTrack + 1, rip.Tracks.Count, rip.DiscId),
            cancellationToken);
        if (encoded == FlacEncodeStatus.Unavailable)
        {
            // Not the fault of the disc: it waits until ffmpeg can be started again.
            rip.Status = CdRipStatus.Queued;
            rip.Stage = null;
            await SaveAsync(rip, cancellationToken);
            return false;
        }

        if (encoded != FlacEncodeStatus.Encoded)
        {
            await FailAsync(rip, CdRipErrorCode.EncodingFailed, cancellationToken);
            return false;
        }

        DateTimeOffset now = timeProvider.GetUtcNow();
        long size = new FileInfo(flac).Length;
        if (import is null)
        {
            import = new ImportItem
            {
                Id = Guid.CreateVersion7(now),
                Origin = ImportOrigin.Cd,
                UserId = rip.UserId,
                FileName = FileNameOf(track.Number, tags.Title),
                Kind = MediaFileKind.Audio,
                Size = size,
                ReceivedBytes = size,
                Status = ImportStatus.Uploading,
                CreatedAt = now,
                UpdatedAt = now,
            };
            await imports.AddAsync(import, cancellationToken);
        }

        track.ImportId = import.Id;
        track.Title = tags.Title;
        track.Artist = tags.Artist?.Text;
        await SaveAsync(rip, cancellationToken);

        Directory.CreateDirectory(staging.FolderPath);
        File.Move(flac, staging.PathOf(import), overwrite: true);
        import.Size = size;
        import.ReceivedBytes = size;
        import.Status = ImportStatus.Queued;
        import.UpdatedAt = timeProvider.GetUtcNow();
        await imports.UpdateAsync(import, cancellationToken);
        await NotifyAsync(import, cancellationToken);
        importSignal.Notify();
        files.TryDelete(wave);
        logger.LogInformation(
            "Track {Number} of rip {RipId} is in the import pipeline as {ImportId}",
            track.Number,
            rip.Id,
            import.Id);
        return true;
    }

    /// <summary>
    /// Ends a rip once the imports of all its tracks ended: the front cover of its release becomes the picture of the
    /// album of its first imported track, if that album has none. Returns <c>false</c> while imports are still on
    /// their way.
    /// </summary>
    private async Task<bool> TryFinishAsync(CdRip rip, CancellationToken cancellationToken)
    {
        Guid? firstTrack = null;
        foreach (CdRipTrack track in rip.Tracks)
        {
            if (track.ImportId is not { } importId
                || await imports.FindAsync(importId, cancellationToken) is not { } import)
            {
                // The import was removed from the list; it counts as ended.
                continue;
            }

            if (import.Status is ImportStatus.Uploading or ImportStatus.Queued or ImportStatus.Processing)
            {
                return false;
            }

            if (import is { Status: ImportStatus.Imported, TrackId: { } trackId })
            {
                firstTrack ??= trackId;
            }
        }

        Guid? albumId = firstTrack is { } songId
            ? await repository.FindAlbumOfTrackAsync(songId, cancellationToken)
            : null;
        rip.AlbumId = albumId;
        string coverPath = files.CoverPathOf(rip.Id);
        if (File.Exists(coverPath))
        {
            rip.CoverStatus = albumId is { } album
                ? await SaveCoverAsync(
                    album,
                    await File.ReadAllBytesAsync(coverPath, cancellationToken),
                    cancellationToken)
                : CdRipCoverStatus.Skipped;
        }

        rip.Status = CdRipStatus.Completed;
        rip.CompletedAt = timeProvider.GetUtcNow();
        await SaveAsync(rip, cancellationToken);
        files.DeleteFolder(rip.Id);
        logger.LogInformation(
            "Rip {RipId} is done: album {AlbumId}, cover {CoverStatus}",
            rip.Id,
            albumId,
            rip.CoverStatus);
        return true;
    }

    /// <summary>
    /// Makes the front cover the picture of the album, like every picture added without an admin: decoded and written
    /// anew as JPEG under the fixed name next to the media files, never replacing a picture there.
    /// </summary>
    private async Task<CdRipCoverStatus> SaveCoverAsync(
        Guid albumId,
        byte[] picture,
        CancellationToken cancellationToken)
    {
        if (await repository.AlbumHasPictureAsync(albumId, cancellationToken))
        {
            return CdRipCoverStatus.AlbumHasCover;
        }

        LibraryCoverPicture prepared = await covers.PrepareAsync(picture, cancellationToken);
        if (!prepared.IsReady)
        {
            logger.LogWarning(
                "The front cover of album {AlbumId} cannot be read: {Failure}",
                albumId,
                prepared.Failure);
            return CdRipCoverStatus.Failed;
        }

        LibraryCoverSaveResult saved =
            await covers.AddAsync(LibraryCoverOwner.Album(albumId), prepared.Content!, cancellationToken);
        return saved.Status switch
        {
            LibraryCoverSaveStatus.Saved => CdRipCoverStatus.Saved,
            LibraryCoverSaveStatus.NameTaken => CdRipCoverStatus.AlbumHasCover,
            _ => CdRipCoverStatus.Failed,
        };
    }

    /// <summary>
    /// The name of the FLAC file of a track as the import shows it, e.g. <c>01 Song.flac</c>; a track without a title
    /// is named after its number (<c>Track 01.flac</c>), which the import pipeline takes as its title. Separators of
    /// paths in the title become <c>-</c>.
    /// </summary>
    internal static string FileNameOf(int number, string? title)
    {
        string digits = number.ToString("00", CultureInfo.InvariantCulture);
        string name = string.IsNullOrWhiteSpace(title)
            ? "Track " + digits
            : digits + " " + title.Replace('/', '-').Replace('\\', '-');
        return ImportFileNames.Clean(name + ".flac") ?? digits + ".flac";
    }

    private async Task FailAsync(CdRip rip, CdRipErrorCode code, CancellationToken cancellationToken)
    {
        rip.Status = CdRipStatus.Failed;
        rip.ErrorCode = code;
        rip.CompletedAt = timeProvider.GetUtcNow();
        await SaveAsync(rip, cancellationToken);
        files.DeleteFolder(rip.Id);
        logger.LogInformation("Rip {RipId} failed: {ErrorCode}", rip.Id, code);
    }

    private async Task SaveAsync(CdRip rip, CancellationToken cancellationToken)
    {
        rip.UpdatedAt = timeProvider.GetUtcNow();
        await repository.UpdateAsync(rip, cancellationToken);
    }

    private async Task NotifyAsync(ImportItem item, CancellationToken cancellationToken)
    {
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
