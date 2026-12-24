using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WaveMP.Core.Imports.Files;
using WaveMP.Core.Imports.Notifications;
using WaveMP.Core.Imports.Options;
using WaveMP.Core.Imports.Queues;
using WaveMP.Core.Scanning.Discoveries;
using WaveMP.Core.Settings.Services;
using WaveMP.Data.Entities;
using WaveMP.Data.Queries;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Imports.Services;

internal sealed class ImportService(
    IImportItemRepository repository,
    ImportStaging staging,
    ImportUploadLocks locks,
    ImportSignal signal,
    IImportNotifier notifier,
    ILibrarySettingsService librarySettings,
    IOptions<ImportOptions> options,
    TimeProvider timeProvider,
    ILogger<ImportService> logger) : IImportService
{
    /// <summary>
    /// The name of a file of a multipart form without a usable name.
    /// </summary>
    private const string UnnamedFile = "file";

    public async Task<ImportStartResult> StartUploadAsync(
        Guid userId,
        string fileName,
        long size,
        CancellationToken cancellationToken = default)
    {
        if (ImportFileNames.Clean(fileName) is not { } name)
        {
            return new ImportStartResult(ImportStartStatus.InvalidFileName);
        }

        if (await KindOfAsync(name, cancellationToken) is not { } kind)
        {
            return new ImportStartResult(ImportStartStatus.UnsupportedFormat);
        }

        if (size > options.Value.MaxFileBytes)
        {
            return new ImportStartResult(ImportStartStatus.TooLarge);
        }

        ImportItem item = NewItem(userId, name, kind, size, ImportStatus.Uploading);
        await repository.AddAsync(item, cancellationToken);
        logger.LogInformation("Upload {ImportId} of {FileName} ({Size} bytes) started", item.Id, name, size);
        await NotifyAsync(item, cancellationToken);
        return new ImportStartResult(ImportStartStatus.Started, item);
    }

    public async Task<ImportAppendResult> AppendAsync(
        Guid id,
        ImportViewer viewer,
        long offset,
        Stream content,
        CancellationToken cancellationToken = default)
    {
        using IDisposable entered = await locks.EnterAsync(id, cancellationToken);
        if (await repository.FindAsync(id, cancellationToken) is not { } item || !viewer.CanSee(item))
        {
            return new ImportAppendResult(ImportAppendStatus.NotFound);
        }

        if (item.Status != ImportStatus.Uploading)
        {
            return new ImportAppendResult(ImportAppendStatus.NotUploading, item);
        }

        if (offset != item.ReceivedBytes)
        {
            return new ImportAppendResult(ImportAppendStatus.OffsetMismatch, item);
        }

        long? written;
        try
        {
            written = await staging.WriteAsync(item, offset, content, item.Size, cancellationToken);
        }
        catch (FileNotFoundException)
        {
            // The received bytes are gone, e.g. the staging folder was cleared: the upload cannot go on.
            await FailAsync(item, ImportErrorCode.FileMissing, cancellationToken);
            return new ImportAppendResult(ImportAppendStatus.NotUploading, item);
        }

        if (written is null)
        {
            return new ImportAppendResult(ImportAppendStatus.TooLarge, item);
        }

        item.ReceivedBytes += written.Value;
        item.UpdatedAt = timeProvider.GetUtcNow();
        bool complete = item.ReceivedBytes == item.Size;
        if (complete)
        {
            item.Status = ImportStatus.Queued;
        }

        await repository.UpdateAsync(item, cancellationToken);
        if (complete)
        {
            logger.LogInformation("Upload {ImportId} of {FileName} is complete", item.Id, item.FileName);
            await NotifyAsync(item, cancellationToken);
            signal.Notify();
        }

        return new ImportAppendResult(ImportAppendStatus.Appended, item);
    }

    public async Task<ImportItem> UploadFileAsync(
        Guid userId,
        string? fileName,
        Stream content,
        CancellationToken cancellationToken = default)
    {
        string name = ImportFileNames.Clean(fileName) ?? UnnamedFile;
        MediaFileKind? kind = await KindOfAsync(name, cancellationToken);
        ImportItem item = NewItem(userId, name, kind ?? MediaFileKind.Audio, 0, ImportStatus.Uploading);
        if (kind is null)
        {
            item.Status = ImportStatus.Rejected;
            item.ErrorCode = ImportErrorCode.UnsupportedFormat;
            item.CompletedAt = item.CreatedAt;
            await repository.AddAsync(item, cancellationToken);
            await NotifyAsync(item, cancellationToken);
            return item;
        }

        await repository.AddAsync(item, cancellationToken);
        long? written;
        try
        {
            written = await staging.WriteAsync(item, 0, content, options.Value.MaxFileBytes, cancellationToken);
        }
        catch
        {
            // The request ended before the file was complete: nothing of it stays.
            staging.Delete(item);
            await repository.RemoveAsync(item.Id, CancellationToken.None);
            throw;
        }

        item.UpdatedAt = timeProvider.GetUtcNow();
        if (written is null)
        {
            staging.Delete(item);
            item.Status = ImportStatus.Rejected;
            item.ErrorCode = ImportErrorCode.TooLarge;
            item.CompletedAt = item.UpdatedAt;
        }
        else
        {
            item.Size = written.Value;
            item.ReceivedBytes = written.Value;
            item.Status = ImportStatus.Queued;
        }

        await repository.UpdateAsync(item, cancellationToken);
        await NotifyAsync(item, cancellationToken);
        if (item.Status == ImportStatus.Queued)
        {
            logger.LogInformation("Upload {ImportId} of {FileName} is complete", item.Id, item.FileName);
            signal.Notify();
        }

        return item;
    }

    public async Task<ImportItem?> GetAsync(
        Guid id,
        ImportViewer viewer,
        CancellationToken cancellationToken = default)
    {
        return await repository.FindAsync(id, cancellationToken) is { } item && viewer.CanSee(item) ? item : null;
    }

    public Task<Page<ImportItem>> ListAsync(
        ImportViewer viewer,
        int offset,
        int limit,
        bool onlyOwn,
        IReadOnlyCollection<ImportStatus> statuses,
        CancellationToken cancellationToken = default)
    {
        Guid? userId = viewer.IsAdmin && !onlyOwn ? null : viewer.UserId;
        return repository.ListAsync(new ImportItemListQuery(offset, limit, userId, statuses), cancellationToken);
    }

    public async Task<ImportRemoveStatus> RemoveAsync(
        Guid id,
        ImportViewer viewer,
        CancellationToken cancellationToken = default)
    {
        using IDisposable entered = await locks.EnterAsync(id, cancellationToken);
        if (await repository.FindAsync(id, cancellationToken) is not { } item || !viewer.CanSee(item))
        {
            return ImportRemoveStatus.NotFound;
        }

        if (item.Status == ImportStatus.Processing
            || (item.Origin == ImportOrigin.Folder && item.Status == ImportStatus.Queued)
            || (item.Origin == ImportOrigin.Cd && item.Status == ImportStatus.Uploading))
        {
            // A file of the import folder that waits is taken anyway; it stays in the folder until the pipeline moves
            // it. A track of a ripped CD is being handed to the pipeline.
            return ImportRemoveStatus.InProgress;
        }

        if (item.Origin != ImportOrigin.Folder && item.Status is ImportStatus.Uploading or ImportStatus.Queued)
        {
            staging.Delete(item);
            logger.LogInformation("Import {ImportId} of {FileName} was canceled", item.Id, item.FileName);
        }

        await repository.RemoveAsync(item.Id, cancellationToken);
        return ImportRemoveStatus.Removed;
    }

    private async Task<MediaFileKind?> KindOfAsync(string fileName, CancellationToken cancellationToken)
    {
        MediaKindClassifier classifier = new(await librarySettings.GetAsync(cancellationToken));
        return classifier.Classify(fileName) is { } kind and (MediaFileKind.Audio or MediaFileKind.Video)
            ? kind
            : null;
    }

    private ImportItem NewItem(Guid userId, string fileName, MediaFileKind kind, long size, ImportStatus status)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();
        return new ImportItem
        {
            Id = Guid.CreateVersion7(now),
            Origin = ImportOrigin.Upload,
            UserId = userId,
            FileName = fileName,
            Kind = kind,
            Size = size,
            Status = status,
            CreatedAt = now,
            UpdatedAt = now,
        };
    }

    private async Task FailAsync(ImportItem item, ImportErrorCode code, CancellationToken cancellationToken)
    {
        item.Status = ImportStatus.Failed;
        item.ErrorCode = code;
        item.UpdatedAt = timeProvider.GetUtcNow();
        item.CompletedAt = item.UpdatedAt;
        await repository.UpdateAsync(item, cancellationToken);
        await NotifyAsync(item, cancellationToken);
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
