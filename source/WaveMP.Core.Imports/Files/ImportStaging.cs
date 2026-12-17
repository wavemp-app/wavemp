using Microsoft.Extensions.Options;
using WaveMP.Core.Imports.Options;
using WaveMP.Core.Scanning.Discoveries;
using WaveMP.Data.Entities;

namespace WaveMP.Core.Imports.Files;

/// <summary>
/// The staging folder of the import pipeline (<c>imports</c> in the data folder): every file waits there under the id
/// of its import and its own extension (e.g. <c>0193....flac</c>) until it is complete and moved into the library.
/// The scan never sees it, since it lies outside the media folders.
/// </summary>
public sealed class ImportStaging(IOptions<ImportOptions> options)
{
    private const int BufferSize = 81_920;

    public string FolderPath => options.Value.StagingPath;

    /// <summary>
    /// The path of the staged file of an import.
    /// </summary>
    public string PathOf(ImportItem item)
    {
        string extension = MediaKindClassifier.ExtensionOf(item.FileName);
        string name = item.Id.ToString("N") + (extension.Length > 0 ? "." + extension : string.Empty);
        return Path.Combine(FolderPath, name);
    }

    /// <summary>
    /// Writes a part of the file at <paramref name="offset"/>; bytes after the offset from an earlier, interrupted part
    /// are dropped first. Stops and drops the part as soon as the file would grow beyond <paramref name="maxLength"/>
    /// (returns <c>null</c>). If writing fails, the file is cut back to the offset. Returns the number of bytes
    /// written.
    /// </summary>
    /// <exception cref="FileNotFoundException">The file is shorter than the offset, e.g. it was deleted.</exception>
    public async Task<long?> WriteAsync(
        ImportItem item,
        long offset,
        Stream content,
        long maxLength,
        CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(FolderPath);
        string path = PathOf(item);
        await using FileStream file = new(
            path,
            offset == 0 ? FileMode.Create : FileMode.Open,
            FileAccess.Write,
            FileShare.None,
            BufferSize,
            FileOptions.Asynchronous);
        if (file.Length < offset)
        {
            throw new FileNotFoundException("The staged file is shorter than the offset of the part.", path);
        }

        file.SetLength(offset);
        file.Position = offset;
        long written = 0;
        try
        {
            byte[] buffer = new byte[BufferSize];
            int read;
            while ((read = await content.ReadAsync(buffer, cancellationToken)) > 0)
            {
                if (offset + written + read > maxLength)
                {
                    file.SetLength(offset);
                    return null;
                }

                await file.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                written += read;
            }

            await file.FlushAsync(cancellationToken);
            return written;
        }
        catch
        {
            file.SetLength(offset);
            throw;
        }
    }

    /// <summary>
    /// The size of the staged file, or <c>null</c> if it is missing.
    /// </summary>
    public long? LengthOf(ImportItem item)
    {
        FileInfo file = new(PathOf(item));
        return file.Exists ? file.Length : null;
    }

    /// <summary>
    /// Deletes the staged file of an import; nothing happens if it is gone.
    /// </summary>
    public void Delete(ImportItem item)
    {
        File.Delete(PathOf(item));
    }
}
