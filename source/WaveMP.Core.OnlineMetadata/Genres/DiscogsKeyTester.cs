using WaveMP.Core.OnlineMetadata.Clients;
using WaveMP.Core.ServiceKeys.Definitions;
using WaveMP.Core.ServiceKeys.Testers;
using WaveMP.Core.ServiceKeys.Values;
using WaveMP.Data.Entities;

namespace WaveMP.Core.OnlineMetadata.Genres;

/// <summary>
/// Tests the personal access token of Discogs in the settings of services (see
/// <see cref="IDiscogsClient.CheckTokenAsync"/>).
/// </summary>
internal sealed class DiscogsKeyTester(IDiscogsClient discogs) : IServiceKeyTester
{
    public ExternalService Service => ExternalService.Discogs;

    public Task<ServiceKeyTestResult> TestAsync(ServiceKeyValues values, CancellationToken cancellationToken = default)
    {
        return discogs.CheckTokenAsync(values.Get(ServiceKeyField.ApiKey), cancellationToken);
    }
}
