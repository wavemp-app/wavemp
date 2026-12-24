using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WaveMP.Core.CdRips.Audio;
using WaveMP.Core.CdRips.Discs;
using WaveMP.Core.CdRips.Files;
using WaveMP.Core.CdRips.Options;
using WaveMP.Core.CdRips.Queues;
using WaveMP.Data.Entities;
using WaveMP.Data.Queries;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.CdRips.Services;

internal sealed class CdRipService(
    ICdRipRepository repository,
    CdRipFiles files,
    CdRipLocks locks,
    CdRipSignal signal,
    IOptions<CdRipOptions> options,
    TimeProvider timeProvider,
    ILogger<CdRipService> logger) : ICdRipService
{
    private const int BufferSize = 81_920;

    public async Task<CdRipCreateResult> CreateAsync(
        Guid userId,
        CreateCdRipCommand command,
        CancellationToken cancellationToken = default)
    {
        DiscToc toc = command.Toc;
        if (toc.Check() is { } problem)
        {
            return new CdRipCreateResult(CdRipCreateStatus.InvalidToc, TocProblem: problem);
        }

        IReadOnlyList<CdTextTrack> texts = command.Tracks ?? [];
        if (texts.Any(text => text.Number < toc.FirstTrack || text.Number > toc.LastTrack)
            || texts.Select(text => text.Number).Distinct().Count() != texts.Count)
        {
            return new CdRipCreateResult(CdRipCreateStatus.InvalidCdTextTrack);
        }

        DateTimeOffset now = timeProvider.GetUtcNow();
        CdRip rip = new()
        {
            Id = Guid.CreateVersion7(now),
            UserId = userId,
            DiscId = toc.DiscId(),
            FirstTrack = toc.FirstTrack,
            LeadOutOffset = toc.LeadOutOffset,
            CdTextAlbumTitle = Clean(command.AlbumTitle),
            CdTextAlbumPerformer = Clean(command.AlbumPerformer),
            Status = CdRipStatus.Uploading,
            CreatedAt = now,
            UpdatedAt = now,
        };
        for (int index = 0; index < toc.TrackOffsets.Count; index++)
        {
            int number = toc.FirstTrack + index;
            CdTextTrack? text = texts.FirstOrDefault(entry => entry.Number == number);
            rip.Tracks.Add(new CdRipTrack
            {
                RipId = rip.Id,
                Number = number,
                Offset = toc.TrackOffsets[index],
                Sectors = toc.SectorsOf(index),
                CdTextTitle = Clean(text?.Title),
                CdTextPerformer = Clean(text?.Performer),
            });
        }

        await repository.AddAsync(rip, cancellationToken);
        logger.LogInformation(
            "Rip {RipId} of disc {DiscId} with {Count} tracks started",
            rip.Id,
            rip.DiscId,
            rip.Tracks.Count);
        return new CdRipCreateResult(CdRipCreateStatus.Created, rip);
    }

    public async Task<CdRipUploadResult> UploadTrackAsync(
        Guid id,
        CdRipViewer viewer,
        int number,
        Stream content,
        CancellationToken cancellationToken = default)
    {
        if (await repository.FindAsync(id, cancellationToken) is not { } rip || !viewer.CanSee(rip))
        {
            return new CdRipUploadResult(CdRipUploadStatus.NotFound);
        }

        if (rip.Tracks.FirstOrDefault(entry => entry.Number == number) is not { } track)
        {
            return new CdRipUploadResult(CdRipUploadStatus.TrackNotFound, rip);
        }

        if (rip.Status != CdRipStatus.Uploading)
        {
            return new CdRipUploadResult(CdRipUploadStatus.NotUploading, rip);
        }

        long tolerance = ToleranceSectors();
        long maxBytes = Math.Min(
            ((track.Sectors + tolerance) * DiscToc.BytesPerSector) + CdRipLimits.MaxWaveHeaderBytes,
            CdRipLimits.MaxTrackBytes);
        Directory.CreateDirectory(files.FolderOf(rip.Id));
        string upload = files.UploadPathOf(rip.Id, number);
        try
        {
            if (await WriteAsync(upload, content, maxBytes, cancellationToken) is not { } written)
            {
                return new CdRipUploadResult(CdRipUploadStatus.TooLarge, rip);
            }

            CdAudioWaveInfo wave = CdAudioWave.Read(upload);
            switch (wave.Status)
            {
                case CdAudioWaveStatus.NotWave:
                    return new CdRipUploadResult(CdRipUploadStatus.NotWave, rip);
                case CdAudioWaveStatus.NotCdAudio:
                    return new CdRipUploadResult(CdRipUploadStatus.NotCdAudio, rip);
            }

            double sectors = (double)wave.AudioBytes / DiscToc.BytesPerSector;
            if (Math.Abs(sectors - track.Sectors) > tolerance)
            {
                logger.LogInformation(
                    "Track {Number} of rip {RipId} has {Sectors} sectors instead of {Expected}",
                    number,
                    rip.Id,
                    sectors,
                    track.Sectors);
                return new CdRipUploadResult(CdRipUploadStatus.LengthMismatch, rip);
            }

            return await KeepAsync(rip.Id, number, upload, written, cancellationToken);
        }
        finally
        {
            files.TryDelete(upload);
        }
    }

    public async Task<CdRip?> GetAsync(Guid id, CdRipViewer viewer, CancellationToken cancellationToken = default)
    {
        return await repository.FindAsync(id, cancellationToken) is { } rip && viewer.CanSee(rip) ? rip : null;
    }

    public Task<Page<CdRip>> ListAsync(
        CdRipViewer viewer,
        int offset,
        int limit,
        bool onlyOwn,
        CancellationToken cancellationToken = default)
    {
        Guid? userId = viewer.IsAdmin && !onlyOwn ? null : viewer.UserId;
        return repository.ListAsync(new CdRipListQuery(offset, limit, userId), cancellationToken);
    }

    public async Task<CdRipRemoveStatus> RemoveAsync(
        Guid id,
        CdRipViewer viewer,
        CancellationToken cancellationToken = default)
    {
        using IDisposable entered = await locks.EnterAsync(id, cancellationToken);
        if (await repository.FindAsync(id, cancellationToken) is not { } rip || !viewer.CanSee(rip))
        {
            return CdRipRemoveStatus.NotFound;
        }

        if (rip.Status is CdRipStatus.Processing or CdRipStatus.Importing)
        {
            return CdRipRemoveStatus.InProgress;
        }

        await repository.RemoveAsync(rip.Id, cancellationToken);
        files.DeleteFolder(rip.Id);
        logger.LogInformation("Rip {RipId} was removed", rip.Id);
        return CdRipRemoveStatus.Removed;
    }

    /// <summary>
    /// The tolerance of the length of a track in sectors.
    /// </summary>
    private long ToleranceSectors()
    {
        return (long)Math.Max(0, options.Value.TrackLengthTolerance.TotalSeconds * DiscToc.SectorsPerSecond);
    }

    /// <summary>
    /// Makes the checked upload the WAV file of its track, unless the rip took no more files in the meantime; the rip
    /// waits for its turn once all tracks are there.
    /// </summary>
    private async Task<CdRipUploadResult> KeepAsync(
        Guid id,
        int number,
        string upload,
        long written,
        CancellationToken cancellationToken)
    {
        using IDisposable entered = await locks.EnterAsync(id, cancellationToken);
        if (await repository.FindAsync(id, cancellationToken) is not { } rip)
        {
            return new CdRipUploadResult(CdRipUploadStatus.NotFound);
        }

        if (rip.Status != CdRipStatus.Uploading)
        {
            return new CdRipUploadResult(CdRipUploadStatus.NotUploading, rip);
        }

        File.Move(upload, files.WavePathOf(id, number), overwrite: true);
        rip.Tracks.First(entry => entry.Number == number).WavBytes = written;
        rip.UpdatedAt = timeProvider.GetUtcNow();
        bool complete = rip.Tracks.All(entry => entry.WavBytes is not null);
        if (complete)
        {
            rip.Status = CdRipStatus.Queued;
        }

        await repository.UpdateAsync(rip, cancellationToken);
        if (complete)
        {
            logger.LogInformation("All tracks of rip {RipId} are there", rip.Id);
            signal.Notify();
        }

        return new CdRipUploadResult(CdRipUploadStatus.Uploaded, rip);
    }

    /// <summary>
    /// Writes the content into the file; returns the number of bytes, or <c>null</c> as soon as it gets larger than
    /// <paramref name="maxBytes"/>.
    /// </summary>
    private static async Task<long?> WriteAsync(
        string path,
        Stream content,
        long maxBytes,
        CancellationToken cancellationToken)
    {
        await using FileStream file = new(
            path,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            BufferSize,
            FileOptions.Asynchronous);
        byte[] buffer = new byte[BufferSize];
        long written = 0;
        int read;
        while ((read = await content.ReadAsync(buffer, cancellationToken)) > 0)
        {
            if (written + read > maxBytes)
            {
                return null;
            }

            await file.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
            written += read;
        }

        return written;
    }

    /// <summary>
    /// A text of the CD-Text without control characters and white space at the ends, in Unicode normal form C, at
    /// most <see cref="CdRipLimits.MaxTextLength"/> characters; <c>null</c> if nothing is left.
    /// </summary>
    internal static string? Clean(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        StringBuilder builder = new(text.Length);
        foreach (char character in text)
        {
            if (!char.IsControl(character))
            {
                builder.Append(character);
            }
        }

        string cleaned = builder.ToString().Trim().Normalize(NormalizationForm.FormC);
        if (cleaned.Length > CdRipLimits.MaxTextLength)
        {
            cleaned = cleaned[..CdRipLimits.MaxTextLength].TrimEnd();
        }

        return cleaned.Length > 0 ? cleaned : null;
    }
}
