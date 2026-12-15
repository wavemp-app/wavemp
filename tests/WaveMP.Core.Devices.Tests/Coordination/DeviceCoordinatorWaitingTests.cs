using AwesomeAssertions;
using WaveMP.Core.Devices.Commands;
using WaveMP.Core.Devices.Coordination;
using WaveMP.Core.Devices.Playbacks;
using WaveMP.Core.Devices.Tests.Fakes;
using WaveMP.Core.Devices.Validations;
using WaveMP.Core.Streaming.PlaybackStates;
using WaveMP.Data.Entities;

namespace WaveMP.Core.Devices.Tests.Coordination;

/// <summary>
/// The waiting songs of a radio on remotes: the active device publishes them with its queue, remotes read them with
/// the queue and play or remove one by its position, and the live state says while a radio starts.
/// </summary>
[TestFixture]
public class DeviceCoordinatorWaitingTests
{
    private readonly Guid _userId = Guid.NewGuid();
    private DeviceTestContext _context = null!;
    private Guid _first;
    private Guid _second;
    private Guid _waitingOne;
    private Guid _waitingTwo;
    private DeviceConnection _laptop = null!;
    private DeviceConnection _phone = null!;

    [SetUp]
    public async Task SetUp()
    {
        _context = new DeviceTestContext();
        _first = _context.AddTrack("First");
        _second = _context.AddTrack("Second");
        _waitingOne = _context.AddTrack("Waiting one");
        _waitingTwo = _context.AddTrack("Waiting two");
        _laptop = await _context.RegisterAsync(_userId, "laptop", remoteControl: true);
        _phone = await _context.RegisterAsync(_userId, "phone", remoteControl: true);
        _context.Notifier.Clear();
    }

    [TearDown]
    public void TearDown()
    {
        _context.Dispose();
    }

    [Test]
    public async Task GetQueueAsync_RadioWithWaitingSongs_ReturnsThemWithTheirSongsInTheirOrder()
    {
        var gone = Guid.NewGuid();
        await PublishAsync([_waitingTwo, gone, _waitingOne]);

        DeviceQueueResult result = await _context.Coordinator.GetQueueAsync(_phone);

        result.Status.Should().Be(CommandStatus.Accepted);
        DeviceQueueView queue = result.Queue!;
        queue.Items.Select(entry => entry.TrackId).Should().Equal(_first, _second);
        queue.Waiting.Select(entry => entry.Position).Should().Equal(0, 1, 2);
        queue.Waiting.Select(entry => entry.TrackId).Should().Equal(_waitingTwo, gone, _waitingOne);
        queue.Waiting.Select(entry => entry.Track?.Title).Should().Equal("Waiting two", null, "Waiting one");
    }

    [Test]
    public async Task GetQueueAsync_WithoutRadio_HasNoWaitingSongs()
    {
        await _context.PlayAsync(_laptop, [_first, _second]);

        DeviceQueueResult result = await _context.Coordinator.GetQueueAsync(_phone);

        result.Queue!.Waiting.Should().BeEmpty();
    }

    [Test]
    public async Task PublishAsync_OtherWaitingSongs_ChangesTheQueueVersion()
    {
        PublishResult first = await PublishAsync([_waitingOne, _waitingTwo]);

        PublishResult same = await PublishAsync([_waitingOne, _waitingTwo], claim: false);
        PublishResult removed = await PublishAsync([_waitingTwo], claim: false);

        same.QueueVersion.Should().Be(first.QueueVersion);
        removed.QueueVersion.Should().Be(removed.Version).And.BeGreaterThan(first.QueueVersion);
        _context.Notifier.Of<LivePlaybackView>(_phone.ConnectionId).Last().QueueVersion
            .Should().Be(removed.QueueVersion);
    }

    [Test]
    public async Task PublishAsync_StartingRadio_ShowsTheRemotesThatItStarts()
    {
        await _context.Coordinator.PublishAsync(
            _laptop,
            new PublishPlaybackCommand(
                true,
                DeviceTestContext.Playback([_first]) with
                {
                    Radio = new PlaybackRadio(PlaybackRadioKind.Personal),
                    RadioStarting = true,
                }));
        await PublishAsync([_waitingOne], claim: false);

        LivePlaybackView[] views = [.. _context.Notifier.Of<LivePlaybackView>(_phone.ConnectionId)];
        views.Select(view => view.RadioStarting).Should().Equal(true, false);
    }

    [TestCase(DeviceCommandType.PlayWaitingEntry)]
    [TestCase(DeviceCommandType.RemoveWaitingEntry)]
    public async Task SendCommandAsync_WaitingSongOfTheSeenQueue_PassesItOn(DeviceCommandType type)
    {
        PublishResult published = await PublishAsync([_waitingOne, _waitingTwo]);
        _context.Notifier.Clear();

        CommandResult result = await _context.Coordinator.SendCommandAsync(
            _phone,
            new DeviceCommand("laptop", type, ExpectedQueueVersion: published.QueueVersion, Index: 1));

        result.Status.Should().Be(CommandStatus.Accepted);
        ReceivedCommand received = _context.Notifier.Of<ReceivedCommand>(_laptop.ConnectionId).Single();
        received.Type.Should().Be(type);
        received.Index.Should().Be(1);
        received.ExpectedQueueVersion.Should().Be(published.QueueVersion);
    }

    [Test]
    public async Task SendCommandAsync_PositionBeyondTheWaitingSongs_IsInvalidAndPassesNothingOn()
    {
        // The queue has two entries, but only one song waits: positions name the waiting songs.
        PublishResult published = await PublishAsync([_waitingOne]);
        _context.Notifier.Clear();

        CommandResult result = await _context.Coordinator.SendCommandAsync(
            _phone,
            new DeviceCommand(
                "laptop",
                DeviceCommandType.PlayWaitingEntry,
                ExpectedQueueVersion: published.QueueVersion,
                Index: 1));

        result.Status.Should().Be(CommandStatus.Invalid);
        result.Errors.Should().ContainSingle().Which.Should().Be(
            new DeviceValidationError("index", DeviceValidationCode.OutOfRange, 0, 0));
        _context.Notifier.Of<ReceivedCommand>(_laptop.ConnectionId).Should().BeEmpty();
    }

    [Test]
    public async Task SendCommandAsync_WaitingSongOfAnOlderQueue_IsAConflict()
    {
        PublishResult seen = await PublishAsync([_waitingOne, _waitingTwo]);
        await PublishAsync([_waitingTwo], claim: false);
        _context.Notifier.Clear();

        CommandResult result = await _context.Coordinator.SendCommandAsync(
            _phone,
            new DeviceCommand(
                "laptop",
                DeviceCommandType.RemoveWaitingEntry,
                ExpectedQueueVersion: seen.QueueVersion,
                Index: 0));

        result.Status.Should().Be(CommandStatus.Conflict);
        _context.Notifier.Of<ReceivedCommand>(_laptop.ConnectionId).Should().BeEmpty();
    }

    [Test]
    public async Task SendCommandAsync_EntryAfterOnlyTheWaitingSongsChanged_IsAccepted()
    {
        PublishResult seen = await PublishAsync([_waitingOne, _waitingTwo]);
        PublishResult changed = await PublishAsync([_waitingTwo], claim: false);
        _context.Notifier.Clear();

        CommandResult result = await _context.Coordinator.SendCommandAsync(
            _phone,
            new DeviceCommand(
                "laptop",
                DeviceCommandType.PlayQueueEntry,
                ExpectedQueueVersion: seen.QueueVersion,
                Index: 1));

        changed.QueueVersion.Should().BeGreaterThan(seen.QueueVersion);
        result.Status.Should().Be(CommandStatus.Accepted);
        _context.Notifier.Of<ReceivedCommand>(_laptop.ConnectionId).Should().ContainSingle();
    }

    [Test]
    public async Task SendCommandAsync_WaitingSongAfterOnlyTheEntriesChanged_IsAccepted()
    {
        PublishResult seen = await PublishAsync([_waitingOne, _waitingTwo]);
        await PublishAsync([_waitingOne, _waitingTwo], claim: false, entries: [_second, _first]);
        _context.Notifier.Clear();

        CommandResult waiting = await _context.Coordinator.SendCommandAsync(
            _phone,
            new DeviceCommand(
                "laptop",
                DeviceCommandType.PlayWaitingEntry,
                ExpectedQueueVersion: seen.QueueVersion,
                Index: 1));
        CommandResult entry = await _context.Coordinator.SendCommandAsync(
            _phone,
            new DeviceCommand(
                "laptop",
                DeviceCommandType.PlayQueueEntry,
                ExpectedQueueVersion: seen.QueueVersion,
                Index: 1));

        waiting.Status.Should().Be(CommandStatus.Accepted);
        entry.Status.Should().Be(CommandStatus.Conflict);
    }

    [Test]
    public async Task SendCommandAsync_QueueVersionNotSeenYet_IsAConflict()
    {
        PublishResult seen = await PublishAsync([_waitingOne]);

        CommandResult result = await _context.Coordinator.SendCommandAsync(
            _phone,
            new DeviceCommand(
                "laptop",
                DeviceCommandType.PlayQueueEntry,
                ExpectedQueueVersion: seen.QueueVersion + 1,
                Index: 0));

        result.Status.Should().Be(CommandStatus.Conflict);
    }

    private Task<PublishResult> PublishAsync(
        IReadOnlyList<Guid> waiting,
        bool claim = true,
        IReadOnlyList<Guid>? entries = null)
    {
        return _context.Coordinator.PublishAsync(
            _laptop,
            new PublishPlaybackCommand(
                claim,
                DeviceTestContext.Playback(entries ?? [_first, _second]) with
                {
                    Queue = new LiveQueueInput(
                        [.. (entries ?? [_first, _second]).Select(id => new PlaybackStateItem(id, false))],
                        false,
                        [],
                        null,
                        waiting),
                    Radio = new PlaybackRadio(PlaybackRadioKind.Personal),
                }));
    }
}
