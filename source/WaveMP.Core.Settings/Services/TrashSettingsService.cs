using Microsoft.Extensions.Logging;
using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Settings.Handlers;
using WaveMP.Core.Settings.Snapshots;
using WaveMP.Core.Settings.Stores;
using WaveMP.Core.Settings.Validations;

namespace WaveMP.Core.Settings.Services;

internal sealed class TrashSettingsService(
    ISettingsStore store,
    SettingsSnapshot<TrashSettings> snapshot,
    IEnumerable<ISettingsChangeHandler<TrashSettings>> handlers,
    ILogger<TrashSettingsService> logger) : ITrashSettingsService
{
    public async Task<TrashSettings> GetAsync(CancellationToken cancellationToken = default)
    {
        TrashSettings stored = await store.GetAsync<TrashSettings>(TrashSettings.Key, cancellationToken);
        if (TrashSettingsValidator.Validate(stored).Count == 0)
        {
            return stored;
        }

        // Only possible if the stored document was changed outside of WaveMP.
        logger.LogWarning("The saved trash settings are invalid; using the defaults");
        return new TrashSettings();
    }

    public async Task<TrashSettingsResult> UpdateAsync(
        UpdateTrashSettingsCommand command,
        CancellationToken cancellationToken = default)
    {
        await snapshot.UpdateLock.WaitAsync(cancellationToken);
        try
        {
            TrashSettings current = await GetAsync(cancellationToken);
            TrashSettings changed = new()
            {
                RetentionDays = command.RetentionDays ?? current.RetentionDays,
            };

            IReadOnlyList<TrashSettingsValidationError> errors = TrashSettingsValidator.Validate(changed);
            if (errors.Count > 0)
            {
                return TrashSettingsResult.Failure(errors);
            }

            await store.SaveAsync(TrashSettings.Key, changed, cancellationToken);
            TrashSettings previous = snapshot.Current;
            snapshot.Set(changed);

            foreach (ISettingsChangeHandler<TrashSettings> handler in handlers)
            {
                try
                {
                    await handler.OnSettingsChangedAsync(previous, changed, cancellationToken);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    logger.LogError(
                        exception,
                        "{Handler} failed to apply the changed trash settings",
                        handler.GetType().Name);
                }
            }

            return TrashSettingsResult.Success(changed);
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
