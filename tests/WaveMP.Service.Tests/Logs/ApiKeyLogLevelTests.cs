using AwesomeAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using WaveMP.Service.ApiKeys;
using WaveMP.Testing.Logs;

namespace WaveMP.Service.Tests.Logs;

/// <summary>
/// Requests with a wrong API key come from anybody who can reach the server, so the shipped configuration logs them
/// like the failed session tokens of ASP.NET Core: from Warning on, and the rest of WaveMP stays at Information. The
/// warnings of the limit of wrong keys stay visible, so the admin sees attempts to guess keys.
/// </summary>
[TestFixture]
public class ApiKeyLogLevelTests
{
    [Test]
    public void ShippedConfiguration_FailedApiKeys_AreNotLoggedBelowWarning()
    {
        LogMessageCollector collector = new();
        using ILoggerFactory factory = CreateFactory(collector);

        ILogger handler = factory.CreateLogger(typeof(ApiKeyAuthenticationHandler).FullName!);
        handler.LogInformation("handler information");
        handler.LogWarning("handler warning");
        factory.CreateLogger("WaveMP.Service.Other").LogInformation("other information");

        collector.Entries.Should().NotContain(entry => entry.Contains("handler information", StringComparison.Ordinal));
        collector.Entries.Should().Contain(entry => entry.Contains("handler warning", StringComparison.Ordinal));
        collector.Entries.Should().Contain(entry => entry.Contains("other information", StringComparison.Ordinal));
    }

    [Test]
    public void ShippedConfiguration_DefaultRaisedToDebug_KeepsFailedApiKeysAtWarning()
    {
        LogMessageCollector collector = new();
        using ILoggerFactory factory = CreateFactory(
            collector,
            new Dictionary<string, string?> { ["Logging:LogLevel:Default"] = "Debug" });

        factory.CreateLogger(typeof(ApiKeyAuthenticationHandler).FullName!).LogInformation("handler information");

        collector.Entries.Should().BeEmpty();
    }

    [Test]
    public void ShippedConfiguration_WarningsOfTheLimitOfWrongApiKeys_AreLogged()
    {
        LogMessageCollector collector = new();
        using ILoggerFactory factory = CreateFactory(collector);

        factory.CreateLogger(typeof(ApiKeyFailureLimiter).FullName!).LogWarning("limit warning");

        collector.Entries.Should().ContainSingle(entry => entry.Contains("limit warning", StringComparison.Ordinal));
    }

    private static ILoggerFactory CreateFactory(
        LogMessageCollector collector,
        IReadOnlyDictionary<string, string?>? overrides = null)
    {
        IConfiguration configuration = new ConfigurationBuilder()
            .AddJsonFile(SettingsPath())
            .AddInMemoryCollection(overrides ?? new Dictionary<string, string?>())
            .Build();
        return LoggerFactory.Create(builder =>
        {
            builder.AddConfiguration(configuration.GetSection("Logging"));
            builder.AddProvider(collector);
        });
    }

    private static string SettingsPath()
    {
        DirectoryInfo? directory = new(TestContext.CurrentContext.TestDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "WaveMP.slnx")))
        {
            directory = directory.Parent;
        }

        directory.Should().NotBeNull("the tests run inside the repository");
        return Path.Combine(directory!.FullName, "source", "WaveMP.Service", "appsettings.json");
    }
}
