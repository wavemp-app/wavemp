using Microsoft.Extensions.Logging;
using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Settings.Handlers;
using WaveMP.Core.Settings.Snapshots;
using WaveMP.Core.Settings.Stores;

namespace WaveMP.Core.Settings.Services;

/// <summary>
/// The settings of the artist pictures. The API key of fanart.tv is not part of them but of the settings of services.
/// </summary>
internal sealed class ArtistPictureSettingsService(
    ISettingsStore store,
    SettingsSnapshot<ArtistPictureSettings> snapshot,
    IEnumerable<ISettingsChangeHandler<ArtistPictureSettings>> handlers,
    ILogger<ArtistPictureSettingsService> logger) : IArtistPictureSettingsService
{
    public Task<ArtistPictureSettings> GetAsync(CancellationToken cancellationToken = default)
    {
        return store.GetAsync<ArtistPictureSettings>(ArtistPictureSettings.Key, cancellationToken);
    }

    public async Task<ArtistPictureSettings> UpdateAsync(
        UpdateArtistPictureSettingsCommand command,
        CancellationToken cancellationToken = default)
    {
        await snapshot.UpdateLock.WaitAsync(cancellationToken);
        try
        {
            ArtistPictureSettings current = await GetAsync(cancellationToken);
            ArtistPictureSettings changed = new()
            {
                OnlineLookupEnabled = command.OnlineLookupEnabled ?? current.OnlineLookupEnabled,
                // A key of an earlier version that the start could not move yet stays for the next attempt.
                LegacyFanartTvApiKey = current.LegacyFanartTvApiKey,
            };

            await store.SaveAsync(ArtistPictureSettings.Key, changed, cancellationToken);
            ArtistPictureSettings previous = snapshot.Current;
            snapshot.Set(changed);
            if (current.OnlineLookupEnabled != changed.OnlineLookupEnabled)
            {
                logger.LogInformation(
                    "Online lookup of artist pictures switched {State}",
                    changed.OnlineLookupEnabled ? "on" : "off");
            }

            foreach (ISettingsChangeHandler<ArtistPictureSettings> handler in handlers)
            {
                try
                {
                    await handler.OnSettingsChangedAsync(previous, changed, cancellationToken);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    logger.LogError(
                        exception,
                        "{Handler} failed to apply the changed settings of the artist pictures",
                        handler.GetType().Name);
                }
            }

            return changed;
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
