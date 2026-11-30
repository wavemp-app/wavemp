using WaveMP.Core.ServiceKeys.Definitions;
using WaveMP.Core.ServiceKeys.Testers;
using WaveMP.Core.ServiceKeys.Values;
using WaveMP.Data.Entities;

namespace WaveMP.Core.Scrobbling.Clients;

/// <summary>
/// Tests the API account of Last.fm in the settings of services (see <see cref="ILastFmClient.CheckApiAccountAsync"/>).
/// </summary>
internal sealed class LastFmApiAccountTester(ILastFmClient lastFm) : IServiceKeyTester
{
    public ExternalService Service => ExternalService.LastFm;

    public Task<ServiceKeyTestResult> TestAsync(
        ServiceKeyValues values,
        CancellationToken cancellationToken = default)
    {
        return lastFm.CheckApiAccountAsync(
            values.Get(ServiceKeyField.ApiKey),
            values.Get(ServiceKeyField.SharedSecret),
            cancellationToken);
    }
}
