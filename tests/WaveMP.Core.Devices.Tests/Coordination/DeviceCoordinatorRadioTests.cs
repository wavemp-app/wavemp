using AwesomeAssertions;
using NSubstitute;
using WaveMP.Core.Devices.Commands;
using WaveMP.Core.Devices.Coordination;
using WaveMP.Core.Devices.Playbacks;
using WaveMP.Core.Devices.Tests.Fakes;
using WaveMP.Core.Devices.Validations;
using WaveMP.Core.Streaming.PlaybackStates;
using WaveMP.Data.Entities;

namespace WaveMP.Core.Devices.Tests.Coordination;

/// <summary>
/// The radio in the live state: the active device publishes the radio it plays, remotes see it with its name, start
/// and stop it with commands, and a hand-over saves it with the playback state.
/// </summary>
[TestFixture]
public class DeviceCoordinatorRadioTests
{
    private readonly Guid _userId = Guid.NewGuid();
    private readonly Guid _genre = Guid.NewGuid();
    private DeviceTestContext _context = null!;
    private Guid _first;
    private Guid _second;
    private DeviceConnection _laptop = null!;
    private DeviceConnection _phone = null!;

    [SetUp]
    public async Task SetUp()
    {
        _context = new DeviceTestContext();
        _context.RadioSeeds[_genre] = "Synthwave";
        _first = _context.AddTrack("First");
        _second = _context.AddTrack("Second");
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
    public async Task PublishAsync_WithRadio_ShowsItWithItsNameToTheRemotes()
    {
        PublishResult result = await PublishRadioAsync(new PlaybackRadio(PlaybackRadioKind.Genre, _genre));

        result.Status.Should().Be(PublishStatus.Accepted);
        LivePlaybackView view = _context.Notifier.Of<LivePlaybackView>(_phone.ConnectionId).Single();
        view.Radio.Should().Be(new PlayingRadio(new PlaybackRadio(PlaybackRadioKind.Genre, _genre), "Synthwave"));
    }

    [Test]
    public async Task PublishAsync_SameRadioAgain_ResolvesItsNameOnce()
    {
        var radio = new PlaybackRadio(PlaybackRadioKind.Genre, _genre);
        await PublishRadioAsync(radio);

        await PublishRadioAsync(radio, claim: false);

        await _context.States.Received(1).ResolveRadioAsync(radio, Arg.Any<CancellationToken>());
        _context.Notifier.Of<LivePlaybackView>(_phone.ConnectionId).Last().Radio!.Name.Should().Be("Synthwave");
    }

    [Test]
    public async Task PublishAsync_RadioWhoseSeedIsGone_KeepsItWithoutName()
    {
        var radio = new PlaybackRadio(PlaybackRadioKind.Artist, Guid.NewGuid());

        await PublishRadioAsync(radio);

        _context.Notifier.Of<LivePlaybackView>(_phone.ConnectionId).Single().Radio
            .Should().Be(new PlayingRadio(radio, null));
    }

    [Test]
    public async Task PublishAsync_WithoutRadio_EndsTheRadio()
    {
        await PublishRadioAsync(new PlaybackRadio(PlaybackRadioKind.Personal));

        await PublishRadioAsync(null, claim: false);

        _context.Notifier.Of<LivePlaybackView>(_phone.ConnectionId).Last().Radio.Should().BeNull();
    }

    [Test]
    public async Task PublishAsync_RadioWithoutSeed_IsInvalid()
    {
        PublishResult result = await PublishRadioAsync(new PlaybackRadio(PlaybackRadioKind.Mood));

        result.Status.Should().Be(PublishStatus.Invalid);
        result.Errors.Should().ContainSingle().Which.Should().Be(
            new DeviceValidationError("playback.radio.seedId", DeviceValidationCode.Required));
    }

    [Test]
    public async Task SendCommandAsync_StartRadio_PassesTheRadioWithItsNameAndTheFirstSongsOn()
    {
        await _context.PlayAsync(_laptop, [_first]);
        _context.Notifier.Clear();

        CommandResult result = await _context.Coordinator.SendCommandAsync(
            _phone,
            new DeviceCommand(
                "laptop",
                DeviceCommandType.StartRadio,
                TrackIds: [_second, Guid.NewGuid()],
                Radio: new PlaybackRadio(PlaybackRadioKind.Genre, _genre)));

        result.Status.Should().Be(CommandStatus.Accepted);
        ReceivedCommand received = _context.Notifier.Of<ReceivedCommand>(_laptop.ConnectionId).Single();
        received.Type.Should().Be(DeviceCommandType.StartRadio);
        received.Radio.Should().Be(
            new PlayingRadio(new PlaybackRadio(PlaybackRadioKind.Genre, _genre), "Synthwave"));
        received.Tracks!.Select(track => track.Id).Should().Equal(_second);
        received.StartIndex.Should().BeNull();
    }

    [Test]
    public async Task SendCommandAsync_StartPersonalRadioWithoutSongs_PassesItOnWithoutSongs()
    {
        await _context.PlayAsync(_laptop, [_first]);
        _context.Notifier.Clear();

        CommandResult result = await _context.Coordinator.SendCommandAsync(
            _phone,
            new DeviceCommand(
                "laptop",
                DeviceCommandType.StartRadio,
                Radio: new PlaybackRadio(PlaybackRadioKind.Personal)));

        result.Status.Should().Be(CommandStatus.Accepted);
        ReceivedCommand received = _context.Notifier.Of<ReceivedCommand>(_laptop.ConnectionId).Single();
        received.Radio.Should().Be(new PlayingRadio(new PlaybackRadio(PlaybackRadioKind.Personal), null));
        received.Tracks.Should().BeEmpty();
    }

    [Test]
    public async Task SendCommandAsync_StartRadioOfAnUnknownSeed_IsInvalidAndPassesNothingOn()
    {
        await _context.PlayAsync(_laptop, [_first]);
        _context.Notifier.Clear();

        CommandResult result = await _context.Coordinator.SendCommandAsync(
            _phone,
            new DeviceCommand(
                "laptop",
                DeviceCommandType.StartRadio,
                Radio: new PlaybackRadio(PlaybackRadioKind.Album, Guid.NewGuid())));

        result.Status.Should().Be(CommandStatus.Invalid);
        result.Errors.Should().ContainSingle().Which.Should().Be(
            new DeviceValidationError("radio.seedId", DeviceValidationCode.InvalidValue));
        _context.Notifier.Of<ReceivedCommand>(_laptop.ConnectionId).Should().BeEmpty();
    }

    [Test]
    public async Task SendCommandAsync_StopRadio_PassesItOn()
    {
        await PublishRadioAsync(new PlaybackRadio(PlaybackRadioKind.Personal));
        _context.Notifier.Clear();

        CommandResult result = await _context.Coordinator.SendCommandAsync(
            _phone,
            new DeviceCommand("laptop", DeviceCommandType.StopRadio));

        result.Status.Should().Be(CommandStatus.Accepted);
        _context.Notifier.Of<ReceivedCommand>(_laptop.ConnectionId).Single().Type
            .Should().Be(DeviceCommandType.StopRadio);
    }

    [Test]
    public async Task TransferAsync_WhileARadioPlays_SavesTheRadioWithTheState()
    {
        var radio = new PlaybackRadio(PlaybackRadioKind.Genre, _genre);
        await PublishRadioAsync(radio);

        CommandResult result = await _context.Coordinator.TransferAsync(
            _laptop,
            new TransferPlaybackCommand("phone", true));

        result.Status.Should().Be(CommandStatus.Accepted);
        await _context.States.Received(1).SaveAsync(
            _userId,
            Arg.Is<SavePlaybackStateCommand>(command => command.Radio == radio && command.DeviceId == "phone"),
            Arg.Any<CancellationToken>());
        _context.Notifier.Of<LivePlaybackView>(_phone.ConnectionId).Last().Radio!.Station.Should().Be(radio);
    }

    private Task<PublishResult> PublishRadioAsync(PlaybackRadio? radio, bool claim = true)
    {
        return _context.Coordinator.PublishAsync(
            _laptop,
            new PublishPlaybackCommand(claim, DeviceTestContext.Playback([_first, _second]) with { Radio = radio }));
    }
}
