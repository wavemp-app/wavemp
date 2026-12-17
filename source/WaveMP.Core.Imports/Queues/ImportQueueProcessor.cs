using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WaveMP.Core.Imports.Files;
using WaveMP.Core.Imports.Notifications;
using WaveMP.Core.Imports.Options;
using WaveMP.Core.Imports.Pipelines;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Imports.Queues;

internal sealed class ImportQueueProcessor(
    IImportItemRepository repository,
    IImportPipeline pipeline,
    ImportStaging staging,
    IImportNotifier notifier,
    IOptions<ImportOptions> options,
    TimeProvider timeProvider,
    ILogger<ImportQueueProcessor> logger) : IImportQueueProcessor
{
    private static readonly ImportStatus[] _uploading = [ImportStatus.Uploading];

    private static readonly ImportStatus[] _finished =
        [ImportStatus.Imported, ImportStatus.Rejected, ImportStatus.Failed];

    private static readonly ImportStatus[] _interrupted = [ImportStatus.Processing];

    private static readonly ImportStatus[] _waiting = [ImportStatus.Queued];

    public async Task CleanUpAsync(CancellationToken cancellationToken = default)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();
        foreach (ImportItem item in await repository.ListUnchangedSinceAsync(
                     _uploading,
                     now - options.Value.UploadTimeout,
                     cancellationToken))
        {
            try
            {
                staging.Delete(item);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                logger.LogWarning(exception, "The staged file of import {ImportId} cannot be deleted", item.Id);
            }

            item.Status = ImportStatus.Failed;
            item.ErrorCode = ImportErrorCode.UploadExpired;
            item.UpdatedAt = now;
            item.CompletedAt = now;
            await repository.UpdateAsync(item, cancellationToken);
            logger.LogInformation("Upload {ImportId} of {FileName} expired", item.Id, item.FileName);
            await NotifyAsync(item, cancellationToken);
        }

        foreach (ImportItem item in await repository.ListUnchangedSinceAsync(
                     _finished,
                     now - options.Value.Retention,
                     cancellationToken))
        {
            await repository.RemoveAsync(item.Id, cancellationToken);
        }
    }

    public async Task<bool> ProcessNextAsync(CancellationToken cancellationToken = default)
    {
        ImportItem? next = (await repository.ListByStatusAsync(_interrupted, 1, cancellationToken)).FirstOrDefault()
            ?? (await repository.ListByStatusAsync(_waiting, 1, cancellationToken)).FirstOrDefault();
        if (next is null)
        {
            return false;
        }

        await pipeline.ProcessAsync(next.Id, cancellationToken);
        return true;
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
