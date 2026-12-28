using Microsoft.Extensions.Logging;
using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Settings.Snapshots;
using WaveMP.Core.Settings.Stores;
using WaveMP.Core.Settings.Validations;

namespace WaveMP.Core.Settings.Services;

internal sealed class SearchServiceSettingsService(
    ISettingsStore store,
    SettingsSnapshot<SearchServiceSettings> snapshot,
    ILogger<SearchServiceSettingsService> logger) : ISearchServiceSettingsService
{
    public async Task<SearchServiceSettings> GetAsync(CancellationToken cancellationToken = default)
    {
        SearchServiceSettings stored = SearchServiceSettingsValidator.Normalize(
            await store.GetAsync<SearchServiceSettings>(SearchServiceSettings.Key, cancellationToken));
        if (SearchServiceSettingsValidator.Validate(stored).Count == 0)
        {
            return stored;
        }

        // Only possible if the stored document was changed outside of WaveMP.
        logger.LogWarning("The saved settings of the search on services are invalid; using the defaults");
        return new SearchServiceSettings();
    }

    public async Task<SearchServiceSettingsResult> UpdateAsync(
        UpdateSearchServiceSettingsCommand command,
        CancellationToken cancellationToken = default)
    {
        await snapshot.UpdateLock.WaitAsync(cancellationToken);
        try
        {
            SearchServiceSettings current = await GetAsync(cancellationToken);
            SearchServiceSettings changed = SearchServiceSettingsValidator.Normalize(new SearchServiceSettings
            {
                Services = command.Services ?? current.Services,
            });

            IReadOnlyList<SearchServiceSettingsValidationError> errors =
                SearchServiceSettingsValidator.Validate(changed);
            if (errors.Count > 0)
            {
                return SearchServiceSettingsResult.Failure(errors);
            }

            await store.SaveAsync(SearchServiceSettings.Key, changed, cancellationToken);
            snapshot.Set(changed);
            return SearchServiceSettingsResult.Success(changed);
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
