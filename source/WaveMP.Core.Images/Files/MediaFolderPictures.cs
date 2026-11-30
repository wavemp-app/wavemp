using System.Globalization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WaveMP.Core.Images.Options;
using WaveMP.Core.Metadata.Files;
using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Settings.Snapshots;

namespace WaveMP.Core.Images.Files;

internal sealed class MediaFolderPictures(
    IMediaFileLocator locator,
    ISettingsSnapshot<LibrarySettings> librarySettings,
    IOptions<LibraryImageOptions> options,
    TimeProvider timeProvider,
    ILogger<MediaFolderPictures> logger) : IMediaFolderPictures
{
    /// <summary>
    /// Start of the hidden temporary names; the scan and the file watcher skip names that start with a dot.
    /// </summary>
    internal const string TemporaryPrefix = ".wavemp-";

    internal const string TemporaryExtension = ".tmp";

    /// <summary>
    /// Temporary files of WaveMP older than this are left over from an interrupted run and are removed.
    /// </summary>
    internal static readonly TimeSpan StaleAfter = TimeSpan.FromHours(1);

    public async Task<PictureWriteResult> WriteAsync(
        PictureTarget target,
        ReadOnlyMemory<byte> picture,
        PictureWriteMode mode,
        CancellationToken cancellationToken = default)
    {
        if (!locator.TryGetFullPath(target.SourceId, target.RelativePath, out string fullPath)
            || Path.GetDirectoryName(fullPath) is not { } folder
            || !Directory.Exists(folder))
        {
            logger.LogInformation(
                "The folder of {File} does not exist in the media folder; the picture is not written there",
                target.RelativePath);
            return PictureWriteResult.Unavailable;
        }

        string temporary = Path.Combine(folder, TemporaryPrefix + Guid.NewGuid().ToString("N") + TemporaryExtension);
        try
        {
            RemoveStaleTemporaries(folder);
            List<string> same = SamePictures(folder, target.BaseName);
            List<string> aside = [];
            if (mode == PictureWriteMode.KeepExisting)
            {
                if (same.Count > 0)
                {
                    return same.Count == 1
                        && string.Equals(Path.GetFileName(same[0]), target.FileName, StringComparison.Ordinal)
                        && await HasContentAsync(same[0], picture, cancellationToken)
                            ? PictureWriteResult.AlreadyThere
                            : PictureWriteResult.NameTaken;
                }
            }
            else
            {
                aside = [.. same.Concat((target.CompetingBaseNames ?? [])
                    .SelectMany(name => SamePictures(folder, name)))
                    .Distinct(StringComparer.Ordinal)];
                await CopyAsideAsync(aside, cancellationToken);
            }

            await WriteCheckedAsync(temporary, picture, cancellationToken);
            File.Move(temporary, fullPath, overwrite: mode == PictureWriteMode.ReplaceExisting);
            if (!await HasContentAsync(fullPath, picture, cancellationToken))
            {
                logger.LogWarning("The picture {File} differs from what was written", target.RelativePath);
                return PictureWriteResult.Unavailable;
            }

            // Only once the new picture is in place; the pictures it replaces have checked copies in the data folder.
            List<string> changed = [target.RelativePath];
            foreach (string replaced in aside)
            {
                // The new picture itself, also under another spelling on a file system that ignores case.
                if (!string.Equals(replaced, fullPath, StringComparison.Ordinal)
                    && !await HasContentAsync(replaced, picture, cancellationToken))
                {
                    File.Delete(replaced);
                    changed.Add(target.RelativePathOf(Path.GetFileName(replaced)));
                }
            }

            return new PictureWriteResult(PictureWriteStatus.Written, changed);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogInformation(
                exception,
                "The picture {File} cannot be written into the media folder",
                target.RelativePath);
            TryDelete(temporary);
            return mode == PictureWriteMode.KeepExisting && File.Exists(fullPath)
                ? PictureWriteResult.NameTaken
                : PictureWriteResult.Unavailable;
        }
    }

    /// <summary>
    /// The pictures of the folder with the base name, without regard to case and with any picture extension of the
    /// library, e.g. <c>cover.png</c> next to a new <c>cover.jpg</c>.
    /// </summary>
    private List<string> SamePictures(string folder, string baseName)
    {
        IReadOnlyList<string> extensions = librarySettings.Current.ImageExtensions;
        return [.. Directory.EnumerateFiles(folder)
            .Where(path =>
                string.Equals(Path.GetFileNameWithoutExtension(path), baseName, StringComparison.OrdinalIgnoreCase)
                && extensions.Contains(Path.GetExtension(path).TrimStart('.'), StringComparer.OrdinalIgnoreCase))
            .Order(StringComparer.Ordinal)];
    }

    /// <summary>
    /// Copies the pictures into a new folder of <c>replaced</c> in the data folder and checks every copy, before any
    /// of them is removed from the media folder.
    /// </summary>
    private async Task CopyAsideAsync(IReadOnlyList<string> pictures, CancellationToken cancellationToken)
    {
        if (pictures.Count == 0)
        {
            return;
        }

        string folder = Path.Combine(
            options.Value.ReplacedPath,
            timeProvider.GetUtcNow().ToString("yyyyMMdd'T'HHmmss", CultureInfo.InvariantCulture)
                + "-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        foreach (string picture in pictures)
        {
            string copy = Path.Combine(folder, Path.GetFileName(picture));
            File.Copy(picture, copy, overwrite: false);
            byte[] original = await File.ReadAllBytesAsync(picture, cancellationToken);
            if (!await HasContentAsync(copy, original, cancellationToken))
            {
                throw new IOException($"The copy of {picture} in the data folder differs from the original.");
            }

            logger.LogInformation("The picture {Picture} is replaced; a copy is kept in {Copy}", picture, copy);
        }
    }

    private static async Task WriteCheckedAsync(
        string path,
        ReadOnlyMemory<byte> picture,
        CancellationToken cancellationToken)
    {
        await using (FileStream stream = new(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            await stream.WriteAsync(picture, cancellationToken);
            stream.Flush(flushToDisk: true);
        }

        if (!await HasContentAsync(path, picture, cancellationToken))
        {
            throw new IOException($"The picture {path} differs from what was written.");
        }
    }

    private static async Task<bool> HasContentAsync(
        string path,
        ReadOnlyMemory<byte> picture,
        CancellationToken cancellationToken)
    {
        FileInfo file = new(path);
        if (!file.Exists || file.Length != picture.Length)
        {
            return false;
        }

        byte[] content = await File.ReadAllBytesAsync(path, cancellationToken);
        return content.AsSpan().SequenceEqual(picture.Span);
    }

    /// <summary>
    /// Removes temporary files of WaveMP that an interrupted run left in the folder.
    /// </summary>
    private void RemoveStaleTemporaries(string folder)
    {
        DateTime limit = timeProvider.GetUtcNow().UtcDateTime - StaleAfter;
        foreach (string file in Directory.EnumerateFiles(folder, TemporaryPrefix + "*" + TemporaryExtension))
        {
            if (File.GetLastWriteTimeUtc(file) < limit)
            {
                TryDelete(file);
            }
        }
    }

    private void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(exception, "The unfinished picture {File} cannot be removed", path);
        }
    }
}
