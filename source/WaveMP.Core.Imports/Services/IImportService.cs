using WaveMP.Data.Entities;
using WaveMP.Data.Queries;

namespace WaveMP.Core.Imports.Services;

/// <summary>
/// Uploads of audio and video files into the import pipeline, and their progress and result. A file is uploaded
/// whole as multipart form or in parts (for large videos): an upload in parts is started with the name and size of
/// the file and takes its parts in order; it can go on after an interruption at the received bytes. Once complete,
/// the file waits for the pipeline.
/// </summary>
public interface IImportService
{
    /// <summary>
    /// Starts an upload in parts for a profile.
    /// </summary>
    Task<ImportStartResult> StartUploadAsync(
        Guid userId,
        string fileName,
        long size,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Writes the next part of an upload, which must start at the received bytes.
    /// </summary>
    Task<ImportAppendResult> AppendAsync(
        Guid id,
        ImportViewer viewer,
        long offset,
        Stream content,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Takes a whole file for a profile, e.g. of a multipart form. A file that is not supported or too large is
    /// rejected at once; otherwise it waits for the pipeline.
    /// </summary>
    Task<ImportItem> UploadFileAsync(
        Guid userId,
        string? fileName,
        Stream content,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// An import the profile may see, or <c>null</c>.
    /// </summary>
    Task<ImportItem?> GetAsync(Guid id, ImportViewer viewer, CancellationToken cancellationToken = default);

    /// <summary>
    /// One page of the imports the profile may see (only its own with <paramref name="onlyOwn"/>), the newest first.
    /// </summary>
    Task<Page<ImportItem>> ListAsync(
        ImportViewer viewer,
        int offset,
        int limit,
        bool onlyOwn,
        IReadOnlyCollection<ImportStatus> statuses,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes an import from the list; an unfinished upload is canceled and its received bytes are deleted. Files
    /// already in the library stay.
    /// </summary>
    Task<ImportRemoveStatus> RemoveAsync(Guid id, ImportViewer viewer, CancellationToken cancellationToken = default);
}
