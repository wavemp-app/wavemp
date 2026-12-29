using WaveMP.Core.OnlineMetadata.Clients;
using WaveMP.Core.ServiceKeys.Definitions;
using WaveMP.Core.ServiceKeys.Testers;
using WaveMP.Core.ServiceKeys.Values;
using WaveMP.Data.Entities;

namespace WaveMP.Core.OnlineMetadata.Genres;

/// <summary>
/// Tests the API key of AcoustID in the settings of services (see <see cref="IAcoustIdClient.CheckApiKeyAsync"/>).
/// </summary>
internal sealed class AcoustIdKeyTester(IAcoustIdClient acoustId) : IServiceKeyTester
{
    public ExternalService Service => ExternalService.AcoustId;

    public Task<ServiceKeyTestResult> TestAsync(ServiceKeyValues values, CancellationToken cancellationToken = default)
    {
        return acoustId.CheckApiKeyAsync(values.Get(ServiceKeyField.ApiKey), cancellationToken);
    }
}
