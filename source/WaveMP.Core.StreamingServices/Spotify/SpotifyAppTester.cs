using WaveMP.Core.ServiceKeys.Definitions;
using WaveMP.Core.ServiceKeys.Testers;
using WaveMP.Core.ServiceKeys.Values;
using WaveMP.Data.Entities;

namespace WaveMP.Core.StreamingServices.Spotify;

/// <summary>
/// Tests the developer app of a profile in the settings of services (see
/// <see cref="ISpotifyAccountsClient.CheckAppAsync"/>).
/// </summary>
internal sealed class SpotifyAppTester(ISpotifyAccountsClient accounts) : IServiceKeyTester
{
    public ExternalService Service => ExternalService.Spotify;

    public Task<ServiceKeyTestResult> TestAsync(
        ServiceKeyValues values,
        CancellationToken cancellationToken = default)
    {
        return accounts.CheckAppAsync(
            new SpotifyApp(values.Get(ServiceKeyField.ClientId), values.Get(ServiceKeyField.ClientSecret)),
            cancellationToken);
    }
}
