using AwesomeAssertions;
using WaveMP.Core.Devices.Coordination;
using WaveMP.Core.Devices.Tests.Fakes;

namespace WaveMP.Core.Devices.Tests.Coordination;

/// <summary>
/// A thumbs down of the profile reaches the active device, so a radio it plays can skip the song.
/// </summary>
[TestFixture]
public class DeviceCoordinatorDislikeTests
{
    private readonly Guid _userId = Guid.NewGuid();
    private DeviceTestContext _context = null!;
    private Guid _first;
    private Guid _second;

    [SetUp]
    public void SetUp()
    {
        _context = new DeviceTestContext();
        _first = _context.AddTrack("First");
        _second = _context.AddTrack("Second");
    }

    [TearDown]
    public void TearDown()
    {
        _context.Dispose();
    }

    [Test]
    public async Task NotifyTrackDislikedAsync_ActiveDeviceAllowsRemoteControl_TellsOnlyIt()
    {
        DeviceConnection laptop = await _context.RegisterAsync(_userId, "laptop", remoteControl: true);
        DeviceConnection phone = await _context.RegisterAsync(_userId, "phone", remoteControl: true);
        DeviceConnection foreign = await _context.RegisterAsync(Guid.NewGuid(), "foreign", remoteControl: true);
        await _context.PlayAsync(laptop, [_first, _second]);
        await _context.PlayAsync(foreign, [_first]);
        _context.Notifier.Clear();

        await _context.Coordinator.NotifyTrackDislikedAsync(_userId, _second);

        _context.Notifier.Of<DislikedTrack>(laptop.ConnectionId).Should().Equal(new DislikedTrack(_second));
        _context.Notifier.Of<DislikedTrack>(phone.ConnectionId).Should().BeEmpty();
        _context.Notifier.Of<DislikedTrack>(foreign.ConnectionId).Should().BeEmpty();
        _context.Notifier.Messages.Should().HaveCount(1, "nothing else changes");
    }

    [Test]
    public async Task NotifyTrackDislikedAsync_ActiveDeviceForbidsRemoteControl_TellsNoDevice()
    {
        DeviceConnection laptop = await _context.RegisterAsync(_userId, "laptop", remoteControl: false);
        await _context.RegisterAsync(_userId, "phone", remoteControl: true);
        await _context.PlayAsync(laptop, [_first]);
        _context.Notifier.Clear();

        await _context.Coordinator.NotifyTrackDislikedAsync(_userId, _first);

        _context.Notifier.Messages.Should().BeEmpty();
    }

    [Test]
    public async Task NotifyTrackDislikedAsync_ActiveDeviceClosed_TellsNoDevice()
    {
        DeviceConnection laptop = await _context.RegisterAsync(_userId, "laptop", remoteControl: true);
        await _context.RegisterAsync(_userId, "phone", remoteControl: true);
        await _context.PlayAsync(laptop, [_first]);
        await _context.Coordinator.DisconnectAsync(laptop);
        _context.Notifier.Clear();

        await _context.Coordinator.NotifyTrackDislikedAsync(_userId, _first);

        _context.Notifier.Messages.Should().BeEmpty();
    }

    [Test]
    public async Task NotifyTrackDislikedAsync_NoDeviceOrNoActiveDevice_TellsNoDevice()
    {
        await _context.Coordinator.NotifyTrackDislikedAsync(_userId, _first);
        await _context.RegisterAsync(_userId, "phone", remoteControl: true);
        _context.Notifier.Clear();

        await _context.Coordinator.NotifyTrackDislikedAsync(_userId, _first);

        _context.Notifier.Messages.Should().BeEmpty();
    }
}
