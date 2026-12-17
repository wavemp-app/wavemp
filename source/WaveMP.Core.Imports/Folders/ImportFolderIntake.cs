using Microsoft.Extensions.Logging;
using WaveMP.Core.Imports.Files;
using WaveMP.Core.Imports.Notifications;
using WaveMP.Core.Imports.Queues;
using WaveMP.Core.Scanning.Discoveries;
using WaveMP.Core.Settings.Services;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Imports.Folders;

/// <summary>
/// Hands complete files of the import folder to the import pipeline: each becomes an import of the origin
/// <see cref="ImportOrigin.Folder"/> without a profile that waits for the pipeline, unless an import of the same file
/// already waits or runs (e.g. after a restart). The file stays in the import folder until the pipeline moves it into
/// the library or into <c>_failed</c>; files that are no audio or video are rejected there as well, so every file
/// that was not imported ends up in <c>_failed</c>.
/// </summary>
internal sealed class ImportFolderIntake(
    IImportItemRepository repository,
    ILibrarySettingsService librarySettings,
    ImportSignal signal,
    IImportNotifier notifier,
    TimeProvider timeProvider,
    ILogger<ImportFolderIntake> logger)
{
    /// <summary>
    /// Longest place of a file in the import folder that an import can keep (the column of its place).
    /// </summary>
    private const int MaxOriginPathLength = 4096;

    private static readonly ImportStatus[] _active = [ImportStatus.Queued, ImportStatus.Processing];

    /// <summary>
    /// Adds an import for every file that has none waiting or running. Returns the new imports.
    /// </summary>
    public async Task<IReadOnlyList<ImportItem>> TakeAsync(
        IReadOnlyCollection<ImportFolderFile> files,
        CancellationToken cancellationToken = default)
    {
        HashSet<string> active = new(
            await repository.ListOriginPathsAsync(ImportOrigin.Folder, _active, cancellationToken),
            StringComparer.Ordinal);
        MediaKindClassifier classifier = new(await librarySettings.GetAsync(cancellationToken));
        List<ImportItem> taken = [];
        foreach (ImportFolderFile file in files)
        {
            if (!active.Add(file.RelativePath))
            {
                continue;
            }

            if (file.RelativePath.Length > MaxOriginPathLength)
            {
                logger.LogWarning("The path of {File} in the import folder is too long; it stays", file.RelativePath);
                continue;
            }

            DateTimeOffset now = timeProvider.GetUtcNow();
            string name = file.RelativePath[(file.RelativePath.LastIndexOf('/') + 1)..];
            ImportItem item = new()
            {
                Id = Guid.CreateVersion7(now),
                Origin = ImportOrigin.Folder,
                OriginPath = file.RelativePath,
                FileName = ImportFileNames.Clean(name) ?? name,
                // Files that are no audio or video are rejected by the pipeline, which puts them into _failed.
                Kind = classifier.Classify(name) is MediaFileKind.Video ? MediaFileKind.Video : MediaFileKind.Audio,
                Size = file.Size,
                ReceivedBytes = file.Size,
                Status = ImportStatus.Queued,
                CreatedAt = now,
                UpdatedAt = now,
            };
            await repository.AddAsync(item, cancellationToken);
            logger.LogInformation(
                "Took {File} ({Size} bytes) from the import folder (import {ImportId})",
                file.RelativePath,
                file.Size,
                item.Id);
            try
            {
                await notifier.ImportChangedAsync(item, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogWarning(exception, "The change of import {ImportId} could not be sent", item.Id);
            }

            taken.Add(item);
        }

        if (taken.Count > 0)
        {
            signal.Notify();
        }

        return taken;
    }
}
