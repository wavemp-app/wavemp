using AwesomeAssertions;
using NSubstitute;
using WaveMP.Core.Scrobbling.Clients;
using WaveMP.Core.Scrobbling.Connections;
using WaveMP.Core.Scrobbling.Options;
using WaveMP.Core.Scrobbling.Queues;
using WaveMP.Core.ServiceKeys.Definitions;
using WaveMP.Core.ServiceKeys.Services;
using WaveMP.Core.ServiceKeys.Values;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Scrobbling.Tests.Connections;

[TestFixture]
public class ScrobbleConnectionServiceTests
{
    private static readonly DateTimeOffset _now = new(2026, 11, 18, 12, 0, 0, TimeSpan.Zero);

    private readonly Guid _userId = Guid.NewGuid();

    private IScrobbleRepository _repository = null!;
    private IScrobbleSender _sender = null!;
    private ScrobbleQueueSignal _signal = null!;
    private IServiceKeyProvider _keys = null!;
    private ScrobbleConnectionService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = Substitute.For<IScrobbleRepository>();
        _repository.ListConnectionsAsync(_userId, Arg.Any<CancellationToken>()).Returns([]);
        _repository.CountQueuedAsync(_userId, Arg.Any<CancellationToken>()).Returns(new Dictionary<Guid, int>());
        _repository.SaveConnectionAsync(Arg.Any<ScrobbleConnection>(), Arg.Any<CancellationToken>())
            .Returns(call => call.Arg<ScrobbleConnection>());
        _sender = Substitute.For<IScrobbleSender>();
        _signal = new ScrobbleQueueSignal();
        _keys = Substitute.For<IServiceKeyProvider>();
        _keys.GetAsync(ExternalService.LastFm, Arg.Any<CancellationToken>())
            .Returns(new ServiceKeyValues(new Dictionary<ServiceKeyField, string>
            {
                [ServiceKeyField.ApiKey] = "api key",
                [ServiceKeyField.SharedSecret] = "secret",
            }));
        ScrobblingOptions options = new() { LastFmAuthorizationUrl = new Uri("https://lastfm.test/api/auth/") };
        TimeProvider time = Substitute.For<TimeProvider>();
        time.GetUtcNow().Returns(_now);
        _service = new ScrobbleConnectionService(
            _repository,
            _sender,
            new FakeProtector(),
            _signal,
            time,
            _keys,
            Microsoft.Extensions.Options.Options.Create(options));
    }

    [TearDown]
    public void TearDown()
    {
        _signal.Dispose();
    }

    [Test]
    public async Task GetStatesAsync_NothingConnected_ListsEveryServiceWithTheLastFmPage()
    {
        IReadOnlyList<ScrobbleServiceState> states = await _service.GetStatesAsync(_userId);

        states.Should().BeEquivalentTo(
            [
                new ScrobbleServiceState(
                    ScrobbleService.LastFm,
                    true,
                    null,
                    0,
                    new Uri("https://lastfm.test/api/auth/?api_key=api%20key")),
                new ScrobbleServiceState(ScrobbleService.ListenBrainz, true, null, 0, null),
            ],
            options => options.WithStrictOrdering());
    }

    [Test]
    public async Task GetStatesAsync_LastFmNotConfigured_IsNotAvailable()
    {
        LastFmNotSetUp();

        IReadOnlyList<ScrobbleServiceState> states = await _service.GetStatesAsync(_userId);

        states[0].IsAvailable.Should().BeFalse();
        states[0].AuthorizationUrl.Should().BeNull();
        states[1].IsAvailable.Should().BeTrue();
    }

    [Test]
    public async Task GetStatesAsync_Connected_AddsTheConnectionAndItsQueue()
    {
        ScrobbleConnection connection = Connection(ScrobbleService.ListenBrainz);
        _repository.ListConnectionsAsync(_userId, Arg.Any<CancellationToken>()).Returns([connection]);
        _repository.CountQueuedAsync(_userId, Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, int> { [connection.Id] = 3 });

        IReadOnlyList<ScrobbleServiceState> states = await _service.GetStatesAsync(_userId);

        states[1].Connection.Should().Be(connection);
        states[1].QueuedCount.Should().Be(3);
        states[0].Connection.Should().BeNull();
    }

    [Test]
    public async Task ConnectAsync_ValidToken_StoresTheProtectedCredentialAndWakesTheQueue()
    {
        _sender.AuthorizeAsync(ScrobbleService.LastFm, "token", Arg.Any<CancellationToken>())
            .Returns(ScrobbleAuthorization.Authorized("listener", "session-key"));

        ScrobbleConnectResult result = await _service.ConnectAsync(_userId, ScrobbleService.LastFm, " token ");

        result.Status.Should().Be(ScrobbleConnectStatus.Connected);
        result.State!.Connection.Should().BeEquivalentTo(new
        {
            UserId = _userId,
            Service = ScrobbleService.LastFm,
            AccountName = "listener",
            ProtectedCredential = FakeProtector.Prefix + "session-key",
            Status = ScrobbleConnectionStatus.Active,
            ConnectedAt = _now,
        });
        (await _signal.WaitAsync(TimeSpan.Zero, CancellationToken.None)).Should().BeTrue();
    }

    [TestCase(ScrobbleAuthorizationStatus.Invalid, ScrobbleConnectStatus.InvalidToken)]
    [TestCase(ScrobbleAuthorizationStatus.Unavailable, ScrobbleConnectStatus.ServiceUnavailable)]
    public async Task ConnectAsync_TokenNotAccepted_StoresNothing(
        ScrobbleAuthorizationStatus authorization,
        ScrobbleConnectStatus expected)
    {
        _sender.AuthorizeAsync(ScrobbleService.ListenBrainz, "token", Arg.Any<CancellationToken>())
            .Returns(new ScrobbleAuthorization(authorization));

        ScrobbleConnectResult result = await _service.ConnectAsync(_userId, ScrobbleService.ListenBrainz, "token");

        result.Status.Should().Be(expected);
        await _repository.DidNotReceiveWithAnyArgs().SaveConnectionAsync(default!, default);
    }

    [Test]
    public async Task ConnectAsync_LastFmNotConfigured_DoesNotAskLastFm()
    {
        LastFmNotSetUp();

        ScrobbleConnectResult result = await _service.ConnectAsync(_userId, ScrobbleService.LastFm, "token");

        result.Status.Should().Be(ScrobbleConnectStatus.NotConfigured);
        await _sender.DidNotReceiveWithAnyArgs().AuthorizeAsync(default, default!, default);
    }

    [Test]
    public async Task DisconnectAsync_Always_DeletesTheConnection()
    {
        _repository.DeleteConnectionAsync(_userId, ScrobbleService.LastFm, Arg.Any<CancellationToken>()).Returns(true);

        bool deleted = await _service.DisconnectAsync(_userId, ScrobbleService.LastFm);

        deleted.Should().BeTrue();
    }

    [Test]
    public async Task TestAsync_NotConnected_SendsNothing()
    {
        ScrobbleTestResult result = await _service.TestAsync(_userId, ScrobbleService.ListenBrainz);

        result.Status.Should().Be(ScrobbleTestStatus.NotConnected);
        result.State.Connection.Should().BeNull();
        await _sender.DidNotReceiveWithAnyArgs().CheckAsync(default, default!, default);
    }

    [Test]
    public async Task TestAsync_AccessAccepted_KeepsAWorkingConnection()
    {
        ScrobbleConnection connection = Connected(ScrobbleService.LastFm, ScrobbleConnectionStatus.Active);
        _sender.CheckAsync(ScrobbleService.LastFm, "credential", Arg.Any<CancellationToken>())
            .Returns(ScrobbleAuthorization.Authorized("listener", "credential"));

        ScrobbleTestResult result = await _service.TestAsync(_userId, ScrobbleService.LastFm);

        result.Status.Should().Be(ScrobbleTestStatus.Working);
        result.State.Connection.Should().BeSameAs(connection);
        await _repository.DidNotReceiveWithAnyArgs().SetConnectionStatusAsync(default, default, default);
    }

    [Test]
    public async Task TestAsync_AccessAcceptedAgain_MakesTheConnectionWorkAndWakesTheQueue()
    {
        ScrobbleConnection connection = Connected(
            ScrobbleService.ListenBrainz,
            ScrobbleConnectionStatus.AuthorizationFailed);
        _sender.CheckAsync(ScrobbleService.ListenBrainz, "credential", Arg.Any<CancellationToken>())
            .Returns(ScrobbleAuthorization.Authorized("listener", "credential"));

        ScrobbleTestResult result = await _service.TestAsync(_userId, ScrobbleService.ListenBrainz);

        result.Status.Should().Be(ScrobbleTestStatus.Working);
        result.State.Connection!.Status.Should().Be(ScrobbleConnectionStatus.Active);
        await _repository.Received(1).SetConnectionStatusAsync(
            connection.Id,
            ScrobbleConnectionStatus.Active,
            Arg.Any<CancellationToken>());
        (await _signal.WaitAsync(TimeSpan.Zero, CancellationToken.None)).Should().BeTrue();
    }

    [Test]
    public async Task TestAsync_AccessRevoked_MarksTheConnectionAsRejected()
    {
        ScrobbleConnection connection = Connected(ScrobbleService.LastFm, ScrobbleConnectionStatus.Active);
        _sender.CheckAsync(ScrobbleService.LastFm, "credential", Arg.Any<CancellationToken>())
            .Returns(ScrobbleAuthorization.Invalid);

        ScrobbleTestResult result = await _service.TestAsync(_userId, ScrobbleService.LastFm);

        result.Status.Should().Be(ScrobbleTestStatus.Rejected);
        await _repository.Received(1).SetConnectionStatusAsync(
            connection.Id,
            ScrobbleConnectionStatus.AuthorizationFailed,
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task TestAsync_ServiceUnavailable_KeepsTheConnectionAsItWas()
    {
        Connected(ScrobbleService.ListenBrainz, ScrobbleConnectionStatus.AuthorizationFailed);
        _sender.CheckAsync(ScrobbleService.ListenBrainz, "credential", Arg.Any<CancellationToken>())
            .Returns(ScrobbleAuthorization.Unavailable);

        ScrobbleTestResult result = await _service.TestAsync(_userId, ScrobbleService.ListenBrainz);

        result.Status.Should().Be(ScrobbleTestStatus.Unavailable);
        result.State.Connection!.Status.Should().Be(ScrobbleConnectionStatus.AuthorizationFailed);
        await _repository.DidNotReceiveWithAnyArgs().SetConnectionStatusAsync(default, default, default);
    }

    [Test]
    public async Task TestAsync_UnreadableCredential_MarksTheConnectionAsRejectedWithoutAskingTheService()
    {
        ScrobbleConnection connection = Connected(ScrobbleService.LastFm, ScrobbleConnectionStatus.Active);
        connection.ProtectedCredential = "not protected";

        ScrobbleTestResult result = await _service.TestAsync(_userId, ScrobbleService.LastFm);

        result.Status.Should().Be(ScrobbleTestStatus.Unreadable);
        await _sender.DidNotReceiveWithAnyArgs().CheckAsync(default, default!, default);
        await _repository.Received(1).SetConnectionStatusAsync(
            connection.Id,
            ScrobbleConnectionStatus.AuthorizationFailed,
            Arg.Any<CancellationToken>());
    }

    private ScrobbleConnection Connected(ScrobbleService service, ScrobbleConnectionStatus status)
    {
        ScrobbleConnection connection = Connection(service);
        connection.Status = status;
        connection.ProtectedCredential = FakeProtector.Prefix + "credential";
        _repository.ListConnectionsAsync(_userId, Arg.Any<CancellationToken>()).Returns([connection]);
        return connection;
    }

    private void LastFmNotSetUp()
    {
        _keys.GetAsync(ExternalService.LastFm, Arg.Any<CancellationToken>()).Returns((ServiceKeyValues?)null);
    }

    private ScrobbleConnection Connection(ScrobbleService service)
    {
        return new ScrobbleConnection
        {
            Id = Guid.NewGuid(),
            UserId = _userId,
            Service = service,
            AccountName = "listener",
            ProtectedCredential = FakeProtector.Prefix + "token",
            Status = ScrobbleConnectionStatus.Active,
            ConnectedAt = _now,
        };
    }
}
