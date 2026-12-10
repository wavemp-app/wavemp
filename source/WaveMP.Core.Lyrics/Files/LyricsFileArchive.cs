using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WaveMP.Core.Lyrics.Options;
using WaveMP.Core.Metadata.Files;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Lyrics.Files;

internal sealed class LyricsFileArchive(
    IReplacedLyricsFileRepository repository,
    IOptions<LyricsOptions> options,
    TimeProvider timeProvider,
    ILogger<LyricsFileArchive> logger) : ILyricsFileArchive
{
    public async Task<ReplacedLyricsFile?> KeepAsync(Guid sourceId, string directoryPath, string fullPath)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();
        VerifiedCopyFolder folder;
        try
        {
            folder = await VerifiedCopies.CopyAsync(options.Value.ReplacedPath, now, [fullPath]);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(
                exception,
                "The lyrics file {File} in {Folder} cannot be copied into the data folder; it is not replaced",
                Path.GetFileName(fullPath),
                directoryPath);
            return null;
        }

        return await RecordAsync(sourceId, directoryPath, folder, ReplacedLyricsOrigin.File, now);
    }

    public async Task<ReplacedLyricsFile?> KeepStoredAsync(
        Guid sourceId,
        string directoryPath,
        string fileName,
        ReadOnlyMemory<byte> content)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();
        VerifiedCopyFolder folder;
        try
        {
            folder = await VerifiedCopies.WriteAsync(options.Value.ReplacedPath, now, fileName, content);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(
                exception,
                "The lyrics of {File} in {Folder} stored in the database cannot be written into the data folder; "
                + "they are not replaced",
                fileName,
                directoryPath);
            return null;
        }

        return await RecordAsync(sourceId, directoryPath, folder, ReplacedLyricsOrigin.Database, now);
    }

    public bool Exists(ReplacedLyricsFile file)
    {
        return VerifiedCopies.Exists(options.Value.ReplacedPath, file.CopyPath);
    }

    public async Task<byte[]?> ReadAsync(ReplacedLyricsFile file, CancellationToken cancellationToken = default)
    {
        try
        {
            byte[]? content = await VerifiedCopies.ReadCheckedAsync(
                options.Value.ReplacedPath,
                file.CopyPath,
                file.Size,
                file.Sha256,
                cancellationToken);
            if (content is null)
            {
                logger.LogWarning("The copy {Copy} of replaced lyrics is missing or damaged", file.CopyPath);
            }

            return content;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(exception, "The copy {Copy} of replaced lyrics cannot be read", file.CopyPath);
            return null;
        }
    }

    /// <summary>
    /// Records the checked copy of one replacement. If it cannot be recorded, the copy is removed again and
    /// <c>null</c> is returned.
    /// </summary>
    private async Task<ReplacedLyricsFile?> RecordAsync(
        Guid sourceId,
        string directoryPath,
        VerifiedCopyFolder folder,
        ReplacedLyricsOrigin origin,
        DateTimeOffset now)
    {
        VerifiedCopy copy = folder.Copies[0];
        ReplacedLyricsFile entry = new()
        {
            Id = Guid.CreateVersion7(now),
            SourceId = sourceId,
            DirectoryPath = directoryPath,
            FileName = copy.FileName,
            Origin = origin,
            CopyPath = copy.CopyPath,
            Size = copy.Size,
            Sha256 = copy.Sha256,
            ReplacedAt = now,
        };
        try
        {
            await repository.AddAsync(entry, CancellationToken.None);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(
                exception,
                "The copy of the lyrics {File} in {Folder} cannot be recorded; they are not replaced",
                copy.FileName,
                directoryPath);
            if (!folder.Discard())
            {
                logger.LogWarning("The unfinished copy in {Folder} cannot be removed", folder.Path);
            }

            return null;
        }

        logger.LogInformation(
            "The lyrics {File} ({Origin}) in {Folder} are replaced; a checked copy is kept as {Copy}",
            entry.FileName,
            origin,
            directoryPath,
            entry.CopyPath);
        return entry;
    }
}
