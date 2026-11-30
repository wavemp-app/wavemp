using System.Collections.Concurrent;
using WaveMP.Data.Entities;

namespace WaveMP.Core.ServiceKeys.Services;

/// <summary>
/// The results of the tests of keys that come from the environment. They are not stored, because the environment can
/// change with every start; until the next start the settings show the last result.
/// </summary>
internal sealed class ServiceKeyEnvironmentTestResults
{
    private readonly ConcurrentDictionary<ExternalService, Tested> _results = new();

    public Tested? Find(ExternalService service)
    {
        return _results.GetValueOrDefault(service);
    }

    public void Set(ExternalService service, ServiceKeyTestResult result, DateTimeOffset testedAt)
    {
        _results[service] = new Tested(result, testedAt);
    }

    public sealed record Tested(ServiceKeyTestResult Result, DateTimeOffset TestedAt);
}
