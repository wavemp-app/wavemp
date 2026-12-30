using System.Net;
using AwesomeAssertions;
using Microsoft.Extensions.Logging;
using WaveMP.Service.ApiKeys;
using WaveMP.Testing.Logs;

namespace WaveMP.Service.Tests.ApiKeys;

/// <summary>
/// The limit of wrong API keys per client: 20 wrong keys within a minute refuse the requests of the client with a key
/// for the rest of the minute, and the admin sees the attempts in the log as one warning per limited client and one
/// summary per minute instead of one line per key.
/// </summary>
[TestFixture]
public class ApiKeyFailureLimiterTests
{
    private const string ValidKey = "wmp_validvalidvalidvalidvalidvalidvalid1";
    private const string OtherKey = "wmp_othervalidothervalidothervalidother2";

    private static readonly IPAddress _client = IPAddress.Parse("203.0.113.7");

    private ManualTimeProvider _time = null!;
    private LogMessageCollector _log = null!;
    private ILoggerFactory _loggers = null!;
    private ApiKeyFailureLimiter _limiter = null!;

    [SetUp]
    public void SetUp()
    {
        _time = new ManualTimeProvider(new DateTimeOffset(2026, 12, 25, 12, 0, 0, TimeSpan.Zero));
        _log = new LogMessageCollector();
        _loggers = LoggerFactory.Create(builder => builder.AddProvider(_log).SetMinimumLevel(LogLevel.Trace));
        _limiter = new ApiKeyFailureLimiter(_time, _loggers.CreateLogger<ApiKeyFailureLimiter>());
    }

    [TearDown]
    public void TearDown()
    {
        _loggers.Dispose();
        _log.Dispose();
    }

    [Test]
    public void RetryAfter_FewerWrongKeysThanTheLimit_IsNull()
    {
        Fail(_client, ApiKeyFailureLimiter.MaxFailures - 1);

        _limiter.RetryAfter(_client).Should().BeNull();
        _log.Entries.Should().BeEmpty();
    }

    [Test]
    public void RetryAfter_LimitReached_IsTheRestOfTheMinuteAndLogsTheClientOnce()
    {
        Fail(_client, 1);
        _time.Advance(TimeSpan.FromSeconds(15));
        Fail(_client, ApiKeyFailureLimiter.MaxFailures + 5);

        _limiter.RetryAfter(_client).Should().Be(TimeSpan.FromSeconds(45));
        _log.Entries.Should().ContainSingle().Which.Should()
            .StartWith("Warning ").And.Contain("203.0.113.7").And.Contain("refused");
    }

    [Test]
    public void RetryAfter_MinuteOver_IsNullAndCountsAgain()
    {
        Fail(_client, ApiKeyFailureLimiter.MaxFailures);

        _time.Advance(ApiKeyFailureLimiter.Window);

        _limiter.RetryAfter(_client).Should().BeNull();
        Fail(_client, ApiKeyFailureLimiter.MaxFailures - 1);
        _limiter.RetryAfter(_client).Should().BeNull();
    }

    [Test]
    public void RetryAfter_OtherClient_IsNotLimited()
    {
        Fail(_client, ApiKeyFailureLimiter.MaxFailures);

        _limiter.RetryAfter(IPAddress.Parse("203.0.113.8")).Should().BeNull();
        _limiter.RetryAfter(IPAddress.Parse("::ffff:203.0.113.7")).Should().NotBeNull();
    }

    [Test]
    public void RetryAfter_OtherAddressOfTheSameIPv6Network_IsLimitedAsWell()
    {
        Fail(IPAddress.Parse("2001:db8:1:2::10"), ApiKeyFailureLimiter.MaxFailures);

        _limiter.RetryAfter(IPAddress.Parse("2001:db8:1:2:abcd::99")).Should().NotBeNull();
        _limiter.RetryAfter(IPAddress.Parse("2001:db8:1:3::10")).Should().BeNull();
        _log.Entries.Should().ContainSingle().Which.Should().Contain("2001:db8:1:2::/64");
    }

    [Test]
    public void RetryAfter_MoreClientsThanCounted_NeverLimitsTheClientsBeyondThem()
    {
        FillCountedClients();

        Fail(IPAddress.Parse("198.51.100.1"), ApiKeyFailureLimiter.MaxFailures);
        Fail(IPAddress.Parse("198.51.100.2"), ApiKeyFailureLimiter.MaxFailures);

        _limiter.RetryAfter(IPAddress.Parse("198.51.100.1")).Should().BeNull();
        _limiter.RetryAfter(IPAddress.Parse("198.51.100.3")).Should().BeNull();
        _limiter.RetryAfter(null).Should().BeNull();
    }

    [Test]
    public void RetryAfter_MoreClientsThanCounted_StillLimitsTheCountedClients()
    {
        IPAddress counted = new(BitConverter.GetBytes(0x0A000000));
        FillCountedClients();

        Fail(counted, ApiKeyFailureLimiter.MaxFailures - 1);
        Fail(IPAddress.Parse("198.51.100.1"), ApiKeyFailureLimiter.MaxFailures);

        _limiter.RetryAfter(counted).Should().NotBeNull();
    }

    [Test]
    public void RetryAfter_LimitedWithAKeyThatWasValid_IsNullAndNotCountedAsRefused()
    {
        _limiter.RecordSuccess(ValidKey);
        Fail(_client, ApiKeyFailureLimiter.MaxFailures);

        _limiter.RetryAfter(_client, ValidKey).Should().BeNull();
        _limiter.RetryAfter(_client, OtherKey).Should().NotBeNull();
        _limiter.RetryAfter(_client).Should().NotBeNull();
        _limiter.WriteSummary();

        _log.Entries.Last().Should().Contain("2 refused requests");
    }

    [Test]
    public void RetryAfter_KeyValidLongerAgoThanRemembered_IsTheWait()
    {
        _limiter.RecordSuccess(ValidKey);
        _time.Advance(ApiKeyFailureLimiter.KeyMemory);
        Fail(_client, ApiKeyFailureLimiter.MaxFailures);

        _limiter.RetryAfter(_client, ValidKey).Should().Be(ApiKeyFailureLimiter.Window);
    }

    [Test]
    public void RetryAfter_KeyValidAgain_IsRememberedFromItsLastUse()
    {
        _limiter.RecordSuccess(ValidKey);
        _time.Advance(ApiKeyFailureLimiter.KeyMemory - TimeSpan.FromMinutes(1));
        _limiter.RecordSuccess(ValidKey);
        _time.Advance(TimeSpan.FromMinutes(2));
        Fail(_client, ApiKeyFailureLimiter.MaxFailures);

        _limiter.RetryAfter(_client, ValidKey).Should().BeNull();
    }

    [Test]
    public void RetryAfter_KeyThatFailedSinceItWasValid_IsTheWait()
    {
        _limiter.RecordSuccess(ValidKey);
        _limiter.RecordFailure(IPAddress.Parse("198.51.100.1"), ValidKey);
        Fail(_client, ApiKeyFailureLimiter.MaxFailures);

        _limiter.RetryAfter(_client, ValidKey).Should().NotBeNull();
    }

    [Test]
    public void RetryAfter_KeyThatWasValidInAnotherProcess_IsTheWait()
    {
        ApiKeyFailureLimiter other = new(_time, _loggers.CreateLogger<ApiKeyFailureLimiter>());
        other.RecordSuccess(ValidKey);
        Fail(_client, ApiKeyFailureLimiter.MaxFailures);

        _limiter.RetryAfter(_client, ValidKey).Should().NotBeNull();
    }

    [Test]
    public void RecordSuccess_MoreKeysThanRemembered_KeepsTheFirstUntilTheyAreForgotten()
    {
        for (int key = 0; key < ApiKeyFailureLimiter.MaxRememberedKeys; key++)
        {
            _limiter.RecordSuccess($"wmp_{key:D40}");
        }

        _limiter.RecordSuccess(ValidKey);
        Fail(_client, ApiKeyFailureLimiter.MaxFailures);

        _limiter.RetryAfter(_client, $"wmp_{0:D40}").Should().BeNull();
        _limiter.RetryAfter(_client, ValidKey).Should().NotBeNull();

        _time.Advance(ApiKeyFailureLimiter.KeyMemory);
        _limiter.RecordSuccess(ValidKey);
        Fail(_client, ApiKeyFailureLimiter.MaxFailures);

        _limiter.RetryAfter(_client, ValidKey).Should().BeNull();
    }

    [Test]
    public void WriteSummary_MoreClientsThanCounted_CountsTheWrongKeysOfTheClientsBeyondThem()
    {
        FillCountedClients();
        Fail(IPAddress.Parse("198.51.100.1"), 3);

        _limiter.WriteSummary();

        _log.Entries.Last().Should().Contain(
            $"{ApiKeyFailureLimiter.MaxClients + 3} requests with a wrong API key from "
                + $"{ApiKeyFailureLimiter.MaxClients} clients");
    }

    [Test]
    public void WriteSummary_WrongKeysAndRefusedRequests_LogsOneWarningWithTheCounts()
    {
        Fail(_client, ApiKeyFailureLimiter.MaxFailures);
        Fail(IPAddress.Parse("203.0.113.8"), 3);
        _limiter.RetryAfter(_client);
        _limiter.RetryAfter(_client);

        _limiter.WriteSummary();

        string summary = _log.Entries.Last();
        summary.Should().StartWith("Warning ")
            .And.Contain($"{ApiKeyFailureLimiter.MaxFailures + 3} requests with a wrong API key from 2 clients")
            .And.Contain("2 refused requests");
    }

    [Test]
    public void WriteSummary_NothingSinceTheLastSummary_LogsNothing()
    {
        Fail(_client, 1);
        _limiter.WriteSummary();
        int entries = _log.Entries.Count;

        _limiter.WriteSummary();

        _log.Entries.Should().HaveCount(entries);
    }

    [TestCase(null, "255.255.255.255")]
    [TestCase("192.0.2.1", "192.0.2.1")]
    [TestCase("::ffff:192.0.2.1", "192.0.2.1")]
    [TestCase("2001:db8:1:2:3:4:5:6", "2001:db8:1:2::")]
    public void Partition_Address_IsTheClientItCounts(string? address, string expected)
    {
        IPAddress? client = address is null ? null : IPAddress.Parse(address);

        ApiKeyFailureLimiter.Partition(client).Should().Be(IPAddress.Parse(expected));
    }

    private void FillCountedClients()
    {
        for (int client = 0; client < ApiKeyFailureLimiter.MaxClients; client++)
        {
            _limiter.RecordFailure(new IPAddress(BitConverter.GetBytes(0x0A000000 + client)));
        }
    }

    private void Fail(IPAddress client, int count)
    {
        for (int failure = 0; failure < count; failure++)
        {
            _limiter.RecordFailure(client);
        }
    }

    private sealed class ManualTimeProvider(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset _now = now;

        public override DateTimeOffset GetUtcNow()
        {
            return _now;
        }

        public void Advance(TimeSpan time)
        {
            _now += time;
        }
    }
}
