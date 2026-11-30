using WaveMP.Core.ServiceKeys.Values;
using WaveMP.Data.Entities;

namespace WaveMP.Core.ServiceKeys.Testers;

/// <summary>
/// Tests the keys of one service with a request to the service that changes nothing there. The project that talks to
/// the service registers it. Never throws for network errors; the result says what happened.
/// </summary>
public interface IServiceKeyTester
{
    /// <summary>
    /// The service it tests.
    /// </summary>
    ExternalService Service { get; }

    Task<ServiceKeyTestResult> TestAsync(ServiceKeyValues values, CancellationToken cancellationToken = default);
}
