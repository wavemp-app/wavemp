using System.Globalization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WaveMP.Core.Images.Options;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Images.Files;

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
        string folderName = now.ToString("yyyyMMdd'T'HHmmss", CultureInfo.InvariantCulture)
            + "-" + Guid.NewGuid().ToString("N");
        string folder = Path.Combine(options.Value.ReplacedPath, folderName);
        bool created = false;
        try
        {
            Directory.CreateDirectory(options.Value.ReplacedPath);
            Directory.CreateDirectory(folder);
            created = true;
            List<ReplacedPicture> entries = [];
            HashSet<string> names = new(StringComparer.OrdinalIgnoreCase);
            foreach (string picture in pictures)
            {
                byte[] original = await File.ReadAllBytesAsync(picture, CancellationToken.None);
                string fileName = Path.GetFileName(picture);

                // Two pictures whose names differ only in case (on a file system that tells them apart) both stay.
                string copyName = fileName;
                for (int number = 2; !names.Add(copyName); number++)
                {
                    copyName = $"{number}-{fileName}";
                }

                string copy = Path.Combine(folder, copyName);
                await WriteNewAsync(copy, original);
                byte[] written = await File.ReadAllBytesAsync(copy, CancellationToken.None);
                if (!written.AsSpan().SequenceEqual(original))
                {
                    throw new IOException($"The copy of {picture} in the data folder differs from the original.");
                }

                entries.Add(new ReplacedPicture
                {
                    Id = Guid.CreateVersion7(now),
                    SourceId = sourceId,
                    DirectoryPath = directoryPath,
                    FileName = fileName,
                    CopyPath = folderName + "/" + copyName,
                    Size = original.LongLength,
                    Sha256 = IReplacedPictureArchive.HashOf(original),
                    ReplacedAt = now,
                });
            }

            await repository.AddAsync(entries, CancellationToken.None);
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
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(
                exception,
                "The pictures in {Folder} cannot be copied into the data folder; nothing is replaced",
                directoryPath);
            if (created)
            {
                RemoveUnrecorded(folder);
            }

            return false;
        }
    }

    public bool Exists(ReplacedPicture picture)
    {
        return PathOf(picture) is { } path && File.Exists(path);
    }

    public async Task<byte[]?> ReadAsync(ReplacedPicture picture, CancellationToken cancellationToken = default)
    {
        if (PathOf(picture) is not { } path)
        {
            return null;
        }

        try
        {
            FileInfo file = new(path);
            if (!file.Exists || file.Length != picture.Size)
            {
                logger.LogWarning("The copy {Copy} of a replaced picture is missing or damaged", picture.CopyPath);
                return null;
            }

            byte[] content = await File.ReadAllBytesAsync(path, cancellationToken);
            if (!string.Equals(IReplacedPictureArchive.HashOf(content), picture.Sha256, StringComparison.Ordinal))
            {
                logger.LogWarning("The copy {Copy} of a replaced picture is damaged", picture.CopyPath);
                return null;
            }

            return content;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(exception, "The copy {Copy} of a replaced picture cannot be read", picture.CopyPath);
            return null;
        }
    }

    /// <summary>
    /// The full path of the copy, or <c>null</c> if the recorded path would leave the folder of the copies.
    /// </summary>
    private string? PathOf(ReplacedPicture picture)
    {
        string root = Path.GetFullPath(options.Value.ReplacedPath);
        string path = Path.GetFullPath(Path.Combine(root, picture.CopyPath));
        string prefix = Path.TrimEndingDirectorySeparator(root) + Path.DirectorySeparatorChar;
        return path.StartsWith(prefix, StringComparison.Ordinal)
            ? path
            : null;
    }

    private static async Task WriteNewAsync(string path, byte[] content)
    {
        await using FileStream stream = new(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        await stream.WriteAsync(content, CancellationToken.None);
        stream.Flush(flushToDisk: true);
    }

    /// <summary>
    /// Removes the new folder of a failed call: it holds only copies of this call, whose originals were not touched.
    /// </summary>
    private void RemoveUnrecorded(string folder)
    {
        try
        {
            Directory.Delete(folder, recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(exception, "The unfinished copies in {Folder} cannot be removed", folder);
        }
    }
}
