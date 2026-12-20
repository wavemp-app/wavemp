using System.Globalization;
using System.Security.Cryptography;

namespace WaveMP.Core.Metadata.Files;

/// <summary>
/// Checked copies of files of the media folder in a folder of the data folder, made before an explicit replacement
/// changes the files: each call copies into a new folder <c>&lt;time&gt;-&lt;guid&gt;</c>, writes every copy as a new
/// file, reads it back and compares it byte by byte with the original. Copies are only ever added here; only the
/// clean-up of the library that an admin confirms removes one that was recorded. The shared path of the replaced
/// pictures and the replaced lyrics (files of the media folder and lyrics of the database, see
/// <see cref="WriteAsync"/>).
/// </summary>
public static class VerifiedCopies
{
    /// <summary>
    /// The SHA-256 of a content as lowercase hexadecimal digits, as recorded with each copy.
    /// </summary>
    public static string HashOf(ReadOnlySpan<byte> content)
    {
        return Convert.ToHexStringLower(SHA256.HashData(content));
    }

    /// <summary>
    /// Copies the files into a new folder of <paramref name="rootPath"/> and checks every copy byte by byte. If a file
    /// cannot be read, a copy cannot be written or differs, the new folder is removed again (it holds only copies of
    /// this call; the originals are never touched) and the exception is thrown.
    /// </summary>
    /// <param name="rootPath">The folder of the copies in the data folder.</param>
    /// <param name="now">The time of the replacement; it names the new folder.</param>
    /// <param name="files">The full paths of the files to copy.</param>
    public static Task<VerifiedCopyFolder> CopyAsync(
        string rootPath,
        DateTimeOffset now,
        IReadOnlyList<string> files)
    {
        return CopyCheckedAsync(rootPath, now, files, file => File.ReadAllBytesAsync(file, CancellationToken.None));
    }

    /// <summary>
    /// Writes content that is kept elsewhere than in a file, e.g. lyrics stored in the database, as a file into a new
    /// folder of <paramref name="rootPath"/> and checks the copy byte by byte. If the copy cannot be written or
    /// differs, the new folder is removed again and the exception is thrown.
    /// </summary>
    /// <param name="rootPath">The folder of the copies in the data folder.</param>
    /// <param name="now">The time of the replacement; it names the new folder.</param>
    /// <param name="fileName">The name of the copy, e.g. the name the file would have in the media folder.</param>
    /// <param name="content">The content to keep.</param>
    public static Task<VerifiedCopyFolder> WriteAsync(
        string rootPath,
        DateTimeOffset now,
        string fileName,
        ReadOnlyMemory<byte> content)
    {
        if (fileName.Length == 0 || !string.Equals(Path.GetFileName(fileName), fileName, StringComparison.Ordinal))
        {
            throw new ArgumentException("The name of the copy must be a file name without folder.", nameof(fileName));
        }

        return CopyCheckedAsync(rootPath, now, [fileName], _ => Task.FromResult(content.ToArray()));
    }

    private static async Task<VerifiedCopyFolder> CopyCheckedAsync(
        string rootPath,
        DateTimeOffset now,
        IReadOnlyList<string> files,
        Func<string, Task<byte[]>> read)
    {
        string folderName = now.ToString("yyyyMMdd'T'HHmmss", CultureInfo.InvariantCulture)
            + "-" + Guid.NewGuid().ToString("N");
        string folder = Path.Combine(rootPath, folderName);
        Directory.CreateDirectory(rootPath);
        Directory.CreateDirectory(folder);
        try
        {
            List<VerifiedCopy> copies = [];
            HashSet<string> names = new(StringComparer.OrdinalIgnoreCase);
            foreach (string file in files)
            {
                byte[] original = await read(file);
                string fileName = Path.GetFileName(file);

                // Two files whose names differ only in case (on a file system that tells them apart) both stay.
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
                    throw new IOException($"The copy of {file} in the data folder differs from the original.");
                }

                copies.Add(new VerifiedCopy(
                    file,
                    fileName,
                    folderName + "/" + copyName,
                    original.LongLength,
                    HashOf(original)));
            }

            return new VerifiedCopyFolder(folder, copies);
        }
        catch
        {
            TryRemove(folder);
            throw;
        }
    }

    /// <summary>
    /// The full path of a copy, or <c>null</c> if the recorded path would leave <paramref name="rootPath"/>.
    /// </summary>
    public static string? PathOf(string rootPath, string copyPath)
    {
        string root = Path.GetFullPath(rootPath);
        string path = Path.GetFullPath(Path.Combine(root, copyPath));
        string prefix = Path.TrimEndingDirectorySeparator(root) + Path.DirectorySeparatorChar;
        return path.StartsWith(prefix, StringComparison.Ordinal)
            ? path
            : null;
    }

    /// <summary>
    /// Whether the copy is still in the data folder.
    /// </summary>
    public static bool Exists(string rootPath, string copyPath)
    {
        return PathOf(rootPath, copyPath) is { } path && File.Exists(path);
    }

    /// <summary>
    /// The content of a copy, checked against its recorded size and SHA-256; <c>null</c> if the copy is gone or
    /// damaged. Errors of reading are thrown.
    /// </summary>
    public static async Task<byte[]?> ReadCheckedAsync(
        string rootPath,
        string copyPath,
        long size,
        string sha256,
        CancellationToken cancellationToken = default)
    {
        if (PathOf(rootPath, copyPath) is not { } path)
        {
            return null;
        }

        FileInfo file = new(path);
        if (!file.Exists || file.Length != size)
        {
            return null;
        }

        byte[] content = await File.ReadAllBytesAsync(path, cancellationToken);
        return string.Equals(HashOf(content), sha256, StringComparison.Ordinal) ? content : null;
    }

    private static async Task WriteNewAsync(string path, byte[] content)
    {
        await using FileStream stream = new(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        await stream.WriteAsync(content, CancellationToken.None);
        stream.Flush(flushToDisk: true);
    }

    internal static bool TryRemove(string folder)
    {
        try
        {
            Directory.Delete(folder, recursive: true);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}

/// <summary>
/// A checked copy of a file of the media folder.
/// </summary>
/// <param name="OriginalPath">The full path of the original; the file name for written content.</param>
/// <param name="FileName">The name of the original.</param>
/// <param name="CopyPath">The path of the copy relative to the folder of the copies, separated by <c>/</c>.</param>
/// <param name="Size">Size in bytes.</param>
/// <param name="Sha256">SHA-256 as lowercase hexadecimal digits.</param>
public sealed record VerifiedCopy(string OriginalPath, string FileName, string CopyPath, long Size, string Sha256);

/// <summary>
/// The new folder of the copies of one call of <see cref="VerifiedCopies.CopyAsync"/> or
/// <see cref="VerifiedCopies.WriteAsync"/>.
/// </summary>
/// <param name="Path">Full path of the folder.</param>
/// <param name="Copies">The copies, in the order of the files.</param>
public sealed record VerifiedCopyFolder(string Path, IReadOnlyList<VerifiedCopy> Copies)
{
    /// <summary>
    /// Removes the folder again, when the copies could not be recorded; their originals were not touched. Returns
    /// <c>false</c> if it cannot be removed.
    /// </summary>
    public bool Discard()
    {
        return VerifiedCopies.TryRemove(Path);
    }
}
