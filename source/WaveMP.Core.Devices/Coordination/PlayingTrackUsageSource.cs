using WaveMP.Core.Streaming.Usages;

namespace WaveMP.Core.Devices.Coordination;

/// <summary>
/// The songs that play (or load) on a device of any profile, from the live state of the devices.
/// </summary>
internal sealed class PlayingTrackUsageSource(DeviceCoordinator coordinator) : ITrackUsageSource
{
    public TrackUsageKind Kind => TrackUsageKind.Playing;

    public Task<IReadOnlyCollection<Guid>> ListTracksInUseAsync(CancellationToken cancellationToken = default)
    {
        return coordinator.ListPlayingTrackIdsAsync(cancellationToken);
    }
}
