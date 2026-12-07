namespace WaveMP.Core.Metadata.Files;

/// <summary>
/// How WaveMP writes a file into the media folder (a picture or a lyrics file): first under a hidden temporary name in
/// its folder (the scan and the file watcher skip names that start with a dot), as a new file, read back and compared,
/// and only then renamed to its name.
/// </summary>
public static class MediaFolderFiles
{
    /// <summary>
    /// Start of the hidden temporary names; the scan and the file watcher skip names that start with a dot.
    /// </summary>
    public const string TemporaryPrefix = ".wavemp-";

    public const string TemporaryExtension = ".tmp";

    /// <summary>
    /// Temporary files of WaveMP older than this are left over from an interrupted run and are removed.
    /// </summary>
    public static readonly TimeSpan StaleAfter = TimeSpan.FromHours(1);

    /// <summary>
    /// A new hidden temporary name in the folder.
    /// </summary>
    public static string TemporaryPathIn(string folder)
    {
        return Path.Combine(folder, TemporaryPrefix + Guid.NewGuid().ToString("N") + TemporaryExtension);
    }

    /// <summary>
    /// Writes the content as a new file (never over an existing one), flushes it to the disk and compares it with the
    /// content; throws an <see cref="IOException"/> if it differs.
    /// </summary>
    public static async Task WriteCheckedAsync(
        string path,
        ReadOnlyMemory<byte> content,
        CancellationToken cancellationToken)
    {
        await using (FileStream stream = new(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            await stream.WriteAsync(content, cancellationToken);
            stream.Flush(flushToDisk: true);
        }

        if (!await HasContentAsync(path, content, cancellationToken))
        {
            throw new IOException($"The file {path} differs from what was written.");
        }
    }

    /// <summary>
    /// Whether the file exists and holds exactly the content.
    /// </summary>
    public static async Task<bool> HasContentAsync(
        string path,
        ReadOnlyMemory<byte> content,
        CancellationToken cancellationToken)
    {
        FileInfo file = new(path);
        if (!file.Exists || file.Length != content.Length)
        {
            return false;
        }

        byte[] actual = await File.ReadAllBytesAsync(path, cancellationToken);
        return actual.AsSpan().SequenceEqual(content.Span);
    }

    /// <summary>
    /// The temporary files of WaveMP in the folder that an interrupted run left behind (older than
    /// <see cref="StaleAfter"/>).
    /// </summary>
    public static IEnumerable<string> StaleTemporariesIn(string folder, DateTimeOffset now)
    {
        DateTime limit = now.UtcDateTime - StaleAfter;
        return Directory.EnumerateFiles(folder, TemporaryPrefix + "*" + TemporaryExtension)
            .Where(file => File.GetLastWriteTimeUtc(file) < limit);
    }
}
