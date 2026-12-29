using System.Text.RegularExpressions;
using AwesomeAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using WaveMP.Core.ServiceKeys.Definitions;
using WaveMP.Core.ServiceKeys.Protection;
using WaveMP.Core.ServiceKeys.Services;
using WaveMP.Core.ServiceKeys.Sources;
using WaveMP.Core.ServiceKeys.States;
using WaveMP.Core.ServiceKeys.Testers;
using WaveMP.Core.ServiceKeys.Tests.Fakes;
using WaveMP.Core.ServiceKeys.Values;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;
using WaveMP.Testing.Logs;

namespace WaveMP.Core.ServiceKeys.Tests.Services;

[TestFixture]
public class ServiceKeyServiceTests
{
    private const string ApiKey = "0123456789abcdefABCDEF0123456789";
    private const string Secret = "fedcba9876543210FEDCBA9876543210";

    private static readonly DateTimeOffset _now = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);

    private readonly Guid _profile = Guid.NewGuid();
    private readonly Guid _otherProfile = Guid.NewGuid();

    private InMemoryServiceKeyRepository _repository = null!;
    private ServiceKeyProtector _protector = null!;
    private Dictionary<string, string?> _environment = null!;
    private IServiceKeyProvider _provider = null!;
    private IServiceKeyTester _lastFmTester = null!;
    private IServiceKeyTester _fanartTvTester = null!;
    private TimeProvider _time = null!;
    private LogMessageCollector _logs = null!;
    private ILoggerFactory _loggerFactory = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = new InMemoryServiceKeyRepository();
        _repository.Users.Add(_profile);
        _repository.Users.Add(_otherProfile);
        _protector = new ServiceKeyProtector(new ReversingDataProtector());
        _environment = [];
        _provider = Substitute.For<IServiceKeyProvider>();
        _lastFmTester = Tester(ExternalService.LastFm, ServiceKeyTestResult.Working);
        _fanartTvTester = Tester(ExternalService.FanartTv, ServiceKeyTestResult.Working);
        _time = Substitute.For<TimeProvider>();
        _time.GetUtcNow().Returns(_now);
        _logs = new LogMessageCollector();
        _loggerFactory = LoggerFactory.Create(builder => builder.AddProvider(_logs)
            .AddFilter<LogMessageCollector>(null, LogLevel.Trace));
    }

    [TearDown]
    public void TearDown()
    {
        _loggerFactory.Dispose();
        _logs.Dispose();
    }

    [Test]
    public async Task ListAsync_NothingSet_ListsTheServicesOfTheServerAsNotSet()
    {
        IReadOnlyList<ServiceKeyState> states = await CreateService().ListAsync(null);

        states.Select(state => state.Definition.Service)
            .Should().Equal(
                ExternalService.LastFm,
                ExternalService.FanartTv,
                ExternalService.AcoustId,
                ExternalService.Discogs,
                ExternalService.AppleMusic,
                ExternalService.YouTube);
        states.Should().AllSatisfy(state =>
        {
            state.Status.Should().Be(ServiceKeyStatus.NotSet);
            state.Source.Should().Be(ServiceKeySource.None);
            state.SetFields.Should().BeEmpty();
        });
    }

    [Test]
    public async Task ListAsync_Profile_ListsOnlyTheServicesOfProfiles()
    {
        IReadOnlyList<ServiceKeyState> states = await CreateService().ListAsync(_profile);

        states.Should().ContainSingle().Which.Definition.Service.Should().Be(ExternalService.Spotify);
        states.Single().Status.Should().Be(ServiceKeyStatus.NotSet);
    }

    [Test]
    public async Task SaveAsync_ValidKeys_StoresThemEncryptedAndTrimmedAsNotTested()
    {
        ServiceKeyResult result = await CreateService().SaveAsync(null, ExternalService.LastFm, Values(
            (ServiceKeyField.ApiKey, $"  {ApiKey} "),
            (ServiceKeyField.SharedSecret, Secret)));

        result.IsDone.Should().BeTrue();
        result.State!.Status.Should().Be(ServiceKeyStatus.NotTested);
        result.State.Source.Should().Be(ServiceKeySource.Settings);
        result.State.SetFields.Should().BeEquivalentTo([ServiceKeyField.ApiKey, ServiceKeyField.SharedSecret]);
        result.State.UpdatedAt.Should().Be(_now);
        ServiceKey stored = _repository.Stored.Should().ContainSingle().Subject;
        stored.UserId.Should().BeNull();
        stored.ProtectedValues.Should().NotContain(ApiKey).And.NotContain(Secret);
        ServiceKeyValues values = _protector.Unprotect(stored.ProtectedValues)!;
        values[ServiceKeyField.ApiKey].Should().Be(ApiKey);
        values[ServiceKeyField.SharedSecret].Should().Be(Secret);
        _provider.Received(1).Invalidate(ExternalService.LastFm);
    }

    [Test]
    public async Task SaveAsync_OneValueEmpty_KeepsTheStoredValue()
    {
        ServiceKeyService service = CreateService();
        await service.SaveAsync(null, ExternalService.LastFm, Values(
            (ServiceKeyField.ApiKey, ApiKey),
            (ServiceKeyField.SharedSecret, Secret)));

        ServiceKeyResult result = await service.SaveAsync(null, ExternalService.LastFm, Values(
            (ServiceKeyField.ApiKey, "NewKey123"),
            (ServiceKeyField.SharedSecret, " ")));

        result.IsDone.Should().BeTrue();
        ServiceKeyValues values = _protector.Unprotect(_repository.Stored.Single().ProtectedValues)!;
        values[ServiceKeyField.ApiKey].Should().Be("NewKey123");
        values[ServiceKeyField.SharedSecret].Should().Be(Secret);
    }

    [Test]
    public async Task SaveAsync_MissingValueWithoutStoredOne_IsRequiredAndSavesNothing()
    {
        ServiceKeyResult result = await CreateService().SaveAsync(
            null,
            ExternalService.LastFm,
            Values((ServiceKeyField.ApiKey, ApiKey)));

        result.Status.Should().Be(ServiceKeyOperationStatus.Invalid);
        result.Errors.Should().Equal(
            new ServiceKeyValidationError(ServiceKeyField.SharedSecret, ServiceKeyErrorReason.Required));
        _repository.Stored.Should().BeEmpty();
    }

    [TestCase("key with spaces", ServiceKeyErrorReason.InvalidFormat)]
    [TestCase("key\nbreak", ServiceKeyErrorReason.InvalidFormat)]
    [TestCase("ünïcode", ServiceKeyErrorReason.InvalidFormat)]
    public async Task SaveAsync_InvalidValue_IsRejectedWithoutTheValue(string value, ServiceKeyErrorReason reason)
    {
        ServiceKeyResult result = await CreateService().SaveAsync(
            null,
            ExternalService.FanartTv,
            Values((ServiceKeyField.ApiKey, value)));

        result.Errors.Should().Equal(new ServiceKeyValidationError(ServiceKeyField.ApiKey, reason));
        _repository.Stored.Should().BeEmpty();
    }

    [Test]
    public async Task SaveAsync_TooLongValue_IsRejectedWithTheLimit()
    {
        ServiceKeyResult result = await CreateService().SaveAsync(
            null,
            ExternalService.FanartTv,
            Values((ServiceKeyField.ApiKey, new string('a', ServiceKeyCatalog.MaxKeyLength + 1))));

        result.Errors.Should().Equal(new ServiceKeyValidationError(
            ServiceKeyField.ApiKey,
            ServiceKeyErrorReason.TooLong,
            ServiceKeyCatalog.MaxKeyLength));
    }

    [Test]
    public async Task SaveAsync_FieldTheServiceDoesNotHave_IsRejected()
    {
        ServiceKeyResult result = await CreateService().SaveAsync(null, ExternalService.FanartTv, Values(
            (ServiceKeyField.ApiKey, ApiKey),
            (ServiceKeyField.SharedSecret, Secret)));

        result.Errors.Should().Equal(
            new ServiceKeyValidationError(ServiceKeyField.SharedSecret, ServiceKeyErrorReason.UnknownField));
    }

    [Test]
    public async Task SaveAsync_KeysOfTheServerForAProfile_AreAnUnknownService()
    {
        ServiceKeyResult result = await CreateService().SaveAsync(
            _profile,
            ExternalService.FanartTv,
            Values((ServiceKeyField.ApiKey, ApiKey)));

        result.Status.Should().Be(ServiceKeyOperationStatus.UnknownService);
        _repository.Stored.Should().BeEmpty();
    }

    [Test]
    public async Task SaveAsync_KeysFromTheEnvironment_CannotBeChanged()
    {
        SetLastFmEnvironment();

        ServiceKeyResult result = await CreateService().SaveAsync(null, ExternalService.LastFm, Values(
            (ServiceKeyField.ApiKey, ApiKey),
            (ServiceKeyField.SharedSecret, Secret)));

        result.Status.Should().Be(ServiceKeyOperationStatus.SetByEnvironment);
        _repository.Stored.Should().BeEmpty();
    }

    [Test]
    public async Task SaveRemoveAndTest_Always_LogOnlyThatKeysChangedNeverTheValues()
    {
        ServiceKeyService service = CreateService();

        await service.SaveAsync(null, ExternalService.LastFm, Values(
            (ServiceKeyField.ApiKey, ApiKey),
            (ServiceKeyField.SharedSecret, Secret)));
        await service.TestAsync(null, ExternalService.LastFm);
        await service.SaveAsync(null, ExternalService.FanartTv, Values((ServiceKeyField.ApiKey, "bad value")));
        await service.RemoveAsync(null, ExternalService.LastFm);

        _logs.Entries.Should().Contain(entry => entry.Contains("Keys of LastFm saved"))
            .And.Contain(entry => entry.Contains("Keys of LastFm tested"))
            .And.Contain(entry => entry.Contains("Keys of LastFm removed"));
        _logs.Entries.Should().AllSatisfy(entry => entry.Should()
            .NotContain(ApiKey).And.NotContain(Secret).And.NotContain("bad value"));
    }

    [Test]
    public async Task RemoveAsync_StoredKeys_RemovesThemAndForgetsTheCache()
    {
        ServiceKeyService service = CreateService();
        await service.SaveAsync(null, ExternalService.FanartTv, Values((ServiceKeyField.ApiKey, ApiKey)));
        _provider.ClearReceivedCalls();

        ServiceKeyResult result = await service.RemoveAsync(null, ExternalService.FanartTv);

        result.State!.Status.Should().Be(ServiceKeyStatus.NotSet);
        _repository.Stored.Should().BeEmpty();
        _provider.Received(1).Invalidate(ExternalService.FanartTv);
    }

    [Test]
    public async Task RemoveAsync_NothingStored_IsNotSet()
    {
        ServiceKeyResult result = await CreateService().RemoveAsync(null, ExternalService.FanartTv);

        result.Status.Should().Be(ServiceKeyOperationStatus.NotSet);
    }

    [TestCase(ServiceKeyTestResult.Working, ServiceKeyStatus.Working, null)]
    [TestCase(ServiceKeyTestResult.Rejected, ServiceKeyStatus.Failed, ServiceKeyFailure.Rejected)]
    [TestCase(ServiceKeyTestResult.Unavailable, ServiceKeyStatus.Failed, ServiceKeyFailure.Unavailable)]
    public async Task TestAsync_StoredKeys_TestsTheValuesAndRecordsTheResult(
        ServiceKeyTestResult tested,
        ServiceKeyStatus status,
        ServiceKeyFailure? failure)
    {
        _fanartTvTester.TestAsync(default!, default).ReturnsForAnyArgs(tested);
        ServiceKeyService service = CreateService();
        await service.SaveAsync(null, ExternalService.FanartTv, Values((ServiceKeyField.ApiKey, ApiKey)));

        ServiceKeyResult result = await service.TestAsync(null, ExternalService.FanartTv);

        result.State!.Status.Should().Be(status);
        result.State.Failure.Should().Be(failure);
        result.State.TestedAt.Should().Be(_now);
        await _fanartTvTester.Received(1).TestAsync(
            Arg.Is<ServiceKeyValues>(values => values[ServiceKeyField.ApiKey] == ApiKey),
            Arg.Any<CancellationToken>());
        (await service.GetAsync(null, ExternalService.FanartTv))!.Status.Should().Be(status);
    }

    [Test]
    public async Task TestAsync_TesterThrows_IsUnavailable()
    {
        _fanartTvTester.TestAsync(default!, default).ThrowsAsyncForAnyArgs(new HttpRequestException("down"));
        ServiceKeyService service = CreateService();
        await service.SaveAsync(null, ExternalService.FanartTv, Values((ServiceKeyField.ApiKey, ApiKey)));

        ServiceKeyResult result = await service.TestAsync(null, ExternalService.FanartTv);

        result.State!.Failure.Should().Be(ServiceKeyFailure.Unavailable);
    }

    [Test]
    public async Task TestAsync_KeysChangedDuringTheTest_KeepsTheNewKeysUntested()
    {
        ServiceKeyService service = CreateService();
        await service.SaveAsync(null, ExternalService.FanartTv, Values((ServiceKeyField.ApiKey, ApiKey)));
        _fanartTvTester.TestAsync(default!, default).ReturnsForAnyArgs(async _ =>
        {
            _time.GetUtcNow().Returns(_now.AddMinutes(1));
            await CreateService().SaveAsync(null, ExternalService.FanartTv, Values((ServiceKeyField.ApiKey, "Newer1")));
            return ServiceKeyTestResult.Working;
        });

        ServiceKeyResult result = await service.TestAsync(null, ExternalService.FanartTv);

        result.State!.Status.Should().Be(ServiceKeyStatus.NotTested);
    }

    [Test]
    public async Task TestAsync_NothingStored_IsNotSet()
    {
        ServiceKeyResult result = await CreateService().TestAsync(null, ExternalService.LastFm);

        result.Status.Should().Be(ServiceKeyOperationStatus.NotSet);
        await _lastFmTester.DidNotReceiveWithAnyArgs().TestAsync(default!, default);
    }

    [Test]
    public async Task UnreadableKeys_AreFailedAndNeverSent()
    {
        _repository.Add(new ServiceKey
        {
            Id = Guid.NewGuid(),
            Service = ExternalService.FanartTv,
            ProtectedValues = "protected with lost keys",
            UpdatedAt = _now,
        });
        ServiceKeyService service = CreateService();

        ServiceKeyState state = (await service.GetAsync(null, ExternalService.FanartTv))!;
        ServiceKeyResult tested = await service.TestAsync(null, ExternalService.FanartTv);

        state.Status.Should().Be(ServiceKeyStatus.Failed);
        state.Failure.Should().Be(ServiceKeyFailure.Unreadable);
        tested.State!.Failure.Should().Be(ServiceKeyFailure.Unreadable);
        await _fanartTvTester.DidNotReceiveWithAnyArgs().TestAsync(default!, default);
    }

    [Test]
    public async Task KeysFromTheEnvironment_ReplaceTheStoredOnesAndKeepTheirTestInMemory()
    {
        ServiceKeyEnvironmentTestResults results = new();
        await CreateService(results: results).SaveAsync(null, ExternalService.LastFm, Values(
            (ServiceKeyField.ApiKey, ApiKey),
            (ServiceKeyField.SharedSecret, Secret)));
        SetLastFmEnvironment();
        ServiceKeyService service = CreateService(results: results);

        ServiceKeyState before = (await service.GetAsync(null, ExternalService.LastFm))!;
        ServiceKeyResult tested = await service.TestAsync(null, ExternalService.LastFm);

        before.Source.Should().Be(ServiceKeySource.Environment);
        before.Status.Should().Be(ServiceKeyStatus.NotTested);
        tested.State!.Status.Should().Be(ServiceKeyStatus.Working);
        await _lastFmTester.Received(1).TestAsync(
            Arg.Is<ServiceKeyValues>(values => values[ServiceKeyField.ApiKey] == "EnvKey"),
            Arg.Any<CancellationToken>());
        // The stored keys stay as they were; they apply again once the variables are gone.
        _repository.Stored.Single().TestResult.Should().BeNull();
        (await service.GetAsync(null, ExternalService.LastFm))!.Status.Should().Be(ServiceKeyStatus.Working);
    }

    [Test]
    public async Task KeysOfProfiles_AreSeparatedByProfile()
    {
        ServiceKeyCatalog catalog = new(
        [
            new ServiceKeyDefinition(
                ExternalService.FanartTv,
                ServiceKeyScope.Profile,
                [new ServiceKeyFieldDefinition(ServiceKeyField.ApiKey, new Regex("^[a-z]+$"), 10)]),
        ]);
        ServiceKeyService service = CreateService(catalog);

        await service.SaveAsync(_profile, ExternalService.FanartTv, Values((ServiceKeyField.ApiKey, "mine")));

        (await service.GetAsync(_profile, ExternalService.FanartTv))!.Status.Should().Be(ServiceKeyStatus.NotTested);
        (await service.GetAsync(_otherProfile, ExternalService.FanartTv))!.Status
            .Should().Be(ServiceKeyStatus.NotSet);
        (await service.GetAsync(null, ExternalService.FanartTv)).Should().BeNull();
        (await service.RemoveAsync(_otherProfile, ExternalService.FanartTv)).Status
            .Should().Be(ServiceKeyOperationStatus.NotSet);
        (await service.TestAsync(_otherProfile, ExternalService.FanartTv)).Status
            .Should().Be(ServiceKeyOperationStatus.NotSet);
        _repository.Stored.Should().ContainSingle().Which.UserId.Should().Be(_profile);
        _provider.DidNotReceiveWithAnyArgs().Invalidate(default);
    }

    [Test]
    public async Task SaveAsync_DeletedProfile_Throws()
    {
        ServiceKeyCatalog catalog = new(
        [
            new ServiceKeyDefinition(
                ExternalService.FanartTv,
                ServiceKeyScope.Profile,
                [new ServiceKeyFieldDefinition(ServiceKeyField.ApiKey, new Regex("^[a-z]+$"), 10)]),
        ]);

        Func<Task> save = () => CreateService(catalog).SaveAsync(
            Guid.NewGuid(),
            ExternalService.FanartTv,
            Values((ServiceKeyField.ApiKey, "mine")));

        await save.Should().ThrowAsync<UserNotFoundException>();
    }

    private ServiceKeyService CreateService(
        ServiceKeyCatalog? catalog = null,
        ServiceKeyEnvironmentTestResults? results = null)
    {
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(_environment).Build();
        return new ServiceKeyService(
            catalog ?? ServiceKeyCatalog.Default,
            _repository,
            _protector,
            new ServiceKeyEnvironment(configuration),
            _provider,
            results ?? new ServiceKeyEnvironmentTestResults(),
            [_lastFmTester, _fanartTvTester],
            _time,
            _loggerFactory.CreateLogger<ServiceKeyService>());
    }

    private void SetLastFmEnvironment()
    {
        _environment[ServiceKeyCatalog.LastFmApiKeyVariable] = "EnvKey";
        _environment[ServiceKeyCatalog.LastFmSharedSecretVariable] = "EnvSecret";
    }

    private static IServiceKeyTester Tester(ExternalService service, ServiceKeyTestResult result)
    {
        IServiceKeyTester tester = Substitute.For<IServiceKeyTester>();
        tester.Service.Returns(service);
        tester.TestAsync(default!, default).ReturnsForAnyArgs(result);
        return tester;
    }

    private static Dictionary<ServiceKeyField, string?> Values(params (ServiceKeyField Field, string? Value)[] values)
    {
        return values.ToDictionary(value => value.Field, value => value.Value);
    }
}
