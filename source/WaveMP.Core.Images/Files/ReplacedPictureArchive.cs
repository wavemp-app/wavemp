using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WaveMP.Core.Images.Options;
using WaveMP.Core.Metadata.Files;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Images.Files;

/// <summary>
/// Keeps the pictures through the shared path of checked copies (<see cref="VerifiedCopies"/>) and records them as
/// <see cref="ReplacedPicture"/>.
/// </summary>
internal sealed class ReplacedPictureArchive(
    IReplacedPictureRepository repository,
    IOptions<LibraryImageOptions> options,
    TimeProvider timeProvider,
    ILogger<ReplacedPictureArchive> logger) : IReplacedPictureArchive
{
    public async Task<bool> KeepAsync(Guid sourceId, string directoryPath, IReadOnlyList<string> pictures)
    {
        if (pictures.Count == 0)
        {
            return true;
        }

        DateTimeOffset now = timeProvider.GetUtcNow();
        VerifiedCopyFolder folder;
        try
        {
            folder = await VerifiedCopies.CopyAsync(options.Value.ReplacedPath, now, pictures);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(
                exception,
                "The pictures in {Folder} cannot be copied into the data folder; nothing is replaced",
                directoryPath);
            return false;
        }

        List<ReplacedPicture> entries = [.. folder.Copies.Select(copy => new ReplacedPicture
        {
            Id = Guid.CreateVersion7(now),
            SourceId = sourceId,
            DirectoryPath = directoryPath,
            FileName = copy.FileName,
            CopyPath = copy.CopyPath,
            Size = copy.Size,
            Sha256 = copy.Sha256,
            ReplacedAt = now,
        })];
        try
        {
            await repository.AddAsync(entries, CancellationToken.None);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(
                exception,
                "The copies of the pictures in {Folder} cannot be recorded; nothing is replaced",
                directoryPath);
            if (!folder.Discard())
            {
                logger.LogWarning("The unfinished copies in {Folder} cannot be removed", folder.Path);
            }

            return false;
        }

        foreach (ReplacedPicture entry in entries)
        {
            logger.LogInformation(
                "The picture {File} in {Folder} is replaced; a checked copy is kept as {Copy}",
                entry.FileName,
                directoryPath,
                entry.CopyPath);
        }

        return true;
    }

    public bool Exists(ReplacedPicture picture)
    {
        return VerifiedCopies.Exists(options.Value.ReplacedPath, picture.CopyPath);
    }

    public async Task<byte[]?> ReadAsync(ReplacedPicture picture, CancellationToken cancellationToken = default)
    {
        try
        {
            byte[]? content = await VerifiedCopies.ReadCheckedAsync(
                options.Value.ReplacedPath,
                picture.CopyPath,
                picture.Size,
                picture.Sha256,
                cancellationToken);
            if (content is null)
            {
                logger.LogWarning("The copy {Copy} of a replaced picture is missing or damaged", picture.CopyPath);
            }

            return content;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(exception, "The copy {Copy} of a replaced picture cannot be read", picture.CopyPath);
            return null;
        }
    }
}
