using Microsoft.Extensions.Logging;
using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Settings.Handlers;
using WaveMP.Core.Settings.Snapshots;
using WaveMP.Core.Settings.Stores;
using WaveMP.Core.Settings.Validations;

namespace WaveMP.Core.Settings.Services;

internal sealed class ImportFolderSettingsService(
    ISettingsStore store,
    SettingsSnapshot<ImportFolderSettings> snapshot,
    IEnumerable<ISettingsChangeHandler<ImportFolderSettings>> handlers,
    ILogger<ImportFolderSettingsService> logger) : IImportFolderSettingsService
{
    public async Task<ImportFolderSettings> GetAsync(CancellationToken cancellationToken = default)
    {
        ImportFolderSettings stored = await store.GetAsync<ImportFolderSettings>(
            ImportFolderSettings.Key,
            cancellationToken);
        if (ImportFolderSettingsValidator.Validate(stored).Count == 0)
        {
            return stored;
        }

        // Only possible if the stored document was changed outside of WaveMP.
        logger.LogWarning("The saved settings of the import folder are invalid; using the defaults");
        return new ImportFolderSettings();
    }

    public async Task<ImportFolderSettingsResult> UpdateAsync(
        UpdateImportFolderSettingsCommand command,
        CancellationToken cancellationToken = default)
    {
        await snapshot.UpdateLock.WaitAsync(cancellationToken);
        try
        {
            ImportFolderSettings current = await GetAsync(cancellationToken);
            ImportFolderSettings changed = new()
            {
                Enabled = command.Enabled ?? current.Enabled,
                PollingIntervalSeconds = command.PollingIntervalSeconds ?? current.PollingIntervalSeconds,
                DuplicateHandling = command.DuplicateHandling ?? current.DuplicateHandling,
            };

            IReadOnlyList<ImportFolderSettingsValidationError> errors =
                ImportFolderSettingsValidator.Validate(changed);
            if (errors.Count > 0)
            {
                return ImportFolderSettingsResult.Failure(errors);
            }

            await store.SaveAsync(ImportFolderSettings.Key, changed, cancellationToken);
            ImportFolderSettings previous = snapshot.Current;
            snapshot.Set(changed);

            foreach (ISettingsChangeHandler<ImportFolderSettings> handler in handlers)
            {
                try
                {
                    await handler.OnSettingsChangedAsync(previous, changed, cancellationToken);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    logger.LogError(
                        exception,
                        "{Handler} failed to apply the changed settings of the import folder",
                        handler.GetType().Name);
                }
            }

            return ImportFolderSettingsResult.Success(changed);
        }
        finally
        {
            snapshot.UpdateLock.Release();
        }
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        snapshot.Set(await GetAsync(cancellationToken));
    }
}
