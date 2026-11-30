using AwesomeAssertions;
using Microsoft.Extensions.Logging;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using WaveMP.Core.ServiceKeys.Definitions;
using WaveMP.Core.ServiceKeys.Imports;
using WaveMP.Core.ServiceKeys.Protection;
using WaveMP.Core.ServiceKeys.Services;
using WaveMP.Core.ServiceKeys.Tests.Fakes;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;
using WaveMP.Testing.Logs;

namespace WaveMP.Core.ServiceKeys.Tests.Imports;

/// <summary>
/// The move of keys of earlier versions; the database part is tested in <c>ServiceKeyImportRepositoryTests</c>.
/// </summary>
[TestFixture]
public class LegacyServiceKeyImporterTests
{
    private static readonly DateTimeOffset _now = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);

    private IServiceKeyImportRepository _repository = null!;
    private IServiceKeyProvider _provider = null!;
    private ServiceKeyProtector _protector = null!;
    private LogMessageCollector _logs = null!;
    private ILoggerFactory _loggerFactory = null!;
    private LegacyServiceKeyImporter _importer = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = Substitute.For<IServiceKeyImportRepository>();
        _provider = Substitute.For<IServiceKeyProvider>();
        _protector = new ServiceKeyProtector(new ReversingDataProtector());
        TimeProvider time = Substitute.For<TimeProvider>();
        time.GetUtcNow().Returns(_now);
        _logs = new LogMessageCollector();
        _loggerFactory = LoggerFactory.Create(builder => builder.AddProvider(_logs)
            .AddFilter<LogMessageCollector>(null, LogLevel.Trace));
        _importer = new LegacyServiceKeyImporter(
            _repository,
            _protector,
            _provider,
            time,
            _loggerFactory.CreateLogger<LegacyServiceKeyImporter>());
    }

    [TearDown]
    public void TearDown()
    {
        _loggerFactory.Dispose();
        _logs.Dispose();
    }

    [Test]
    public async Task RunAsync_KeyOfFanartTv_IsMovedEncryptedAsTheApiKey()
    {
        string? protectedKey = null;
        _repository.ImportAsync(default!, default!, default, default).ReturnsForAnyArgs(call =>
        {
            protectedKey = call.Arg<Func<string, string>>()("Key123");
            return LegacyServiceKeyImportStatus.Imported;
        });

        IReadOnlyDictionary<ExternalService, LegacyServiceKeyImportStatus> results = await _importer.RunAsync();

        results.Should().Equal(new Dictionary<ExternalService, LegacyServiceKeyImportStatus>
        {
            [ExternalService.FanartTv] = LegacyServiceKeyImportStatus.Imported,
        });
        await _repository.Received(1).ImportAsync(
            new LegacyServiceKey("artist-pictures", "fanartTvApiKey", ExternalService.FanartTv),
            Arg.Any<Func<string, string>>(),
            _now,
            Arg.Any<CancellationToken>());
        protectedKey.Should().NotContain("Key123");
        _protector.Unprotect(protectedKey!)![ServiceKeyField.ApiKey].Should().Be("Key123");
        _provider.Received(1).Invalidate(ExternalService.FanartTv);
        _logs.Entries.Should().AllSatisfy(entry => entry.Should().NotContain("Key123"));
    }

    [TestCase(LegacyServiceKeyImportStatus.NothingToImport)]
    [TestCase(LegacyServiceKeyImportStatus.KeptNewer)]
    [TestCase(LegacyServiceKeyImportStatus.EmptyRemoved)]
    [TestCase(LegacyServiceKeyImportStatus.Unreadable)]
    public async Task RunAsync_NothingNewStored_KeepsTheCache(LegacyServiceKeyImportStatus status)
    {
        _repository.ImportAsync(default!, default!, default, default).ReturnsForAnyArgs(status);

        await _importer.RunAsync();

        _provider.DidNotReceiveWithAnyArgs().Invalidate(default);
    }

    [Test]
    public async Task RunAsync_DatabaseFails_LogsTheErrorAndGoesOn()
    {
        _repository.ImportAsync(default!, default!, default, default)
            .ThrowsAsyncForAnyArgs(new InvalidOperationException("broken"));

        IReadOnlyDictionary<ExternalService, LegacyServiceKeyImportStatus> results = await _importer.RunAsync();

        results.Should().BeEmpty();
        _logs.Entries.Should().Contain(entry => entry.StartsWith("Error") && entry.Contains("next start"));
    }

    [Test]
    public async Task RunAsync_Cancelled_Throws()
    {
        _repository.ImportAsync(default!, default!, default, default)
            .ThrowsAsyncForAnyArgs(new OperationCanceledException());

        Func<Task> run = () => _importer.RunAsync();

        await run.Should().ThrowAsync<OperationCanceledException>();
    }
}
