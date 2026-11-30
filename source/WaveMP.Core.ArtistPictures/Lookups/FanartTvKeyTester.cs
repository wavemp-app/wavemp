using WaveMP.Core.OnlineMetadata.Clients;
using WaveMP.Core.ServiceKeys.Definitions;
using WaveMP.Core.ServiceKeys.Testers;
using WaveMP.Core.ServiceKeys.Values;
using WaveMP.Data.Entities;

namespace WaveMP.Core.ArtistPictures.Lookups;

/// <summary>
/// Tests the API key of fanart.tv in the settings of services (see <see cref="IFanartTvClient.CheckApiKeyAsync"/>).
/// </summary>
internal sealed class FanartTvKeyTester(IFanartTvClient fanartTv) : IServiceKeyTester
{
    public ExternalService Service => ExternalService.FanartTv;

    public Task<ServiceKeyTestResult> TestAsync(
        ServiceKeyValues values,
        CancellationToken cancellationToken = default)
    {
        return fanartTv.CheckApiKeyAsync(values.Get(ServiceKeyField.ApiKey), cancellationToken);
    }
}
