using WaveMP.Core.ServiceKeys.Definitions;
using WaveMP.Core.ServiceKeys.Testers;
using WaveMP.Core.ServiceKeys.Values;
using WaveMP.Data.Entities;

namespace WaveMP.Core.StreamingServices.YouTube;

/// <summary>
/// Tests the OAuth client of the server in the settings of services (see
/// <see cref="IYouTubeAccountsClient.CheckAppAsync"/>).
/// </summary>
internal sealed class YouTubeAppTester(IYouTubeAccountsClient accounts) : IServiceKeyTester
{
    public ExternalService Service => ExternalService.YouTube;

    public Task<ServiceKeyTestResult> TestAsync(
        ServiceKeyValues values,
        CancellationToken cancellationToken = default)
    {
        return accounts.CheckAppAsync(
            new YouTubeApp(values.Get(ServiceKeyField.ClientId), values.Get(ServiceKeyField.ClientSecret)),
            cancellationToken);
    }
}
