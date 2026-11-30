using Microsoft.Extensions.Logging;
using WaveMP.Core.ServiceKeys.Definitions;
using WaveMP.Core.ServiceKeys.Protection;
using WaveMP.Core.ServiceKeys.Services;
using WaveMP.Core.ServiceKeys.Values;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.ServiceKeys.Imports;

/// <summary>
/// Moves the keys that earlier versions kept in plain text in the server settings into the settings of services,
/// encrypted, on every start (see <see cref="IServiceKeyImportRepository"/>): the API key of fanart.tv from the
/// settings of the artist pictures. A move that fails changes nothing, is logged and is repeated on the next start.
/// </summary>
public sealed class LegacyServiceKeyImporter(
    IServiceKeyImportRepository repository,
    IServiceKeyProtector protector,
    IServiceKeyProvider provider,
    TimeProvider timeProvider,
    ILogger<LegacyServiceKeyImporter> logger)
{
    /// <summary>
    /// The API key of fanart.tv, which earlier versions kept in the settings group <c>artist-pictures</c>.
    /// </summary>
    public static LegacyServiceKey FanartTv { get; } =
        new("artist-pictures", "fanartTvApiKey", ExternalService.FanartTv);

    /// <summary>
    /// The keys that are moved.
    /// </summary>
    public static IReadOnlyList<LegacyServiceKey> Keys { get; } = [FanartTv];

    /// <summary>
    /// Moves every key that is still in the settings. Returns what happened per key.
    /// </summary>
    public async Task<IReadOnlyDictionary<ExternalService, LegacyServiceKeyImportStatus>> RunAsync(
        CancellationToken cancellationToken = default)
    {
        Dictionary<ExternalService, LegacyServiceKeyImportStatus> results = [];
        foreach (LegacyServiceKey legacy in Keys)
        {
            LegacyServiceKeyImportStatus status;
            try
            {
                status = await repository.ImportAsync(
                    legacy,
                    key => protector.Protect(new ServiceKeyValues(
                        new Dictionary<ServiceKeyField, string> { [ServiceKeyField.ApiKey] = key })),
                    timeProvider.GetUtcNow(),
                    cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // The key stays in the settings; the next start tries again.
                logger.LogError(
                    exception,
                    "The key of {Service} could not be moved from the settings {SettingsGroup}; trying again on the "
                    + "next start",
                    legacy.Service,
                    legacy.SettingsKey);
                continue;
            }

            results[legacy.Service] = status;
            Log(legacy, status);
            if (status is LegacyServiceKeyImportStatus.Imported or LegacyServiceKeyImportStatus.ReplacedOlder)
            {
                provider.Invalidate(legacy.Service);
            }
        }

        return results;
    }

    private void Log(LegacyServiceKey legacy, LegacyServiceKeyImportStatus status)
    {
        switch (status)
        {
            case LegacyServiceKeyImportStatus.Imported:
            case LegacyServiceKeyImportStatus.ReplacedOlder:
                logger.LogInformation(
                    "Moved the key of {Service} from the settings {SettingsGroup} to the settings of services "
                    + "({Status})",
                    legacy.Service,
                    legacy.SettingsKey,
                    status);
                break;
            case LegacyServiceKeyImportStatus.KeptNewer:
                logger.LogWarning(
                    "The settings {SettingsGroup} held an older key of {Service}; the newer saved key stays",
                    legacy.SettingsKey,
                    legacy.Service);
                break;
            case LegacyServiceKeyImportStatus.Unreadable:
                logger.LogWarning(
                    "The settings {SettingsGroup} cannot be read; a key of {Service} in them was not moved",
                    legacy.SettingsKey,
                    legacy.Service);
                break;
            default:
                break;
        }
    }
}
