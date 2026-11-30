using AwesomeAssertions;
using Microsoft.Extensions.Configuration;
using WaveMP.Core.ServiceKeys.Definitions;
using WaveMP.Core.ServiceKeys.Sources;
using WaveMP.Core.ServiceKeys.Values;
using WaveMP.Data.Entities;

namespace WaveMP.Core.ServiceKeys.Tests.Sources;

[TestFixture]
public class ServiceKeyEnvironmentTests
{
    private static readonly ServiceKeyDefinition _lastFm = ServiceKeyCatalog.Default.Find(ExternalService.LastFm)!;
    private static readonly ServiceKeyDefinition _fanartTv = ServiceKeyCatalog.Default.Find(ExternalService.FanartTv)!;

    [Test]
    public void Read_EveryVariableSet_ReturnsTheTrimmedValues()
    {
        ServiceKeyEnvironment environment = Create(new()
        {
            [ServiceKeyCatalog.LastFmApiKeyVariable] = " key ",
            [ServiceKeyCatalog.LastFmSharedSecretVariable] = "secret",
        });

        ServiceKeyValues values = environment.Read(_lastFm)!;

        values[ServiceKeyField.ApiKey].Should().Be("key");
        values[ServiceKeyField.SharedSecret].Should().Be("secret");
        environment.IsIncomplete(_lastFm).Should().BeFalse();
    }

    [TestCase(null)]
    [TestCase(" ")]
    public void Read_OneVariableMissing_IgnoresTheEnvironment(string? secret)
    {
        ServiceKeyEnvironment environment = Create(new()
        {
            [ServiceKeyCatalog.LastFmApiKeyVariable] = "key",
            [ServiceKeyCatalog.LastFmSharedSecretVariable] = secret,
        });

        environment.Read(_lastFm).Should().BeNull();
        environment.IsIncomplete(_lastFm).Should().BeTrue();
    }

    [Test]
    public void Read_NothingSet_IsNullAndNotIncomplete()
    {
        ServiceKeyEnvironment environment = Create([]);

        environment.Read(_lastFm).Should().BeNull();
        environment.IsIncomplete(_lastFm).Should().BeFalse();
    }

    [Test]
    public void Read_ServiceWithoutVariables_IsNull()
    {
        Create([]).Read(_fanartTv).Should().BeNull();
        Create([]).IsIncomplete(_fanartTv).Should().BeFalse();
    }

    private static ServiceKeyEnvironment Create(Dictionary<string, string?> variables)
    {
        return new ServiceKeyEnvironment(new ConfigurationBuilder().AddInMemoryCollection(variables).Build());
    }
}
