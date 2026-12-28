using WaveMP.Core.Settings.Groups;

namespace WaveMP.Core.Settings.Services;

/// <summary>
/// Reads and changes the settings of "Search on ...".
/// </summary>
public interface ISearchServiceSettingsService
{
    Task<SearchServiceSettings> GetAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Checks and saves the changes. Valid changes apply at once: the snapshot is replaced.
    /// </summary>
    Task<SearchServiceSettingsResult> UpdateAsync(
        UpdateSearchServiceSettingsCommand command,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Loads the saved settings into the snapshot. Runs on start, after the migrations.
    /// </summary>
    Task InitializeAsync(CancellationToken cancellationToken = default);
}
