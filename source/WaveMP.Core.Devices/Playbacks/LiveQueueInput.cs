using WaveMP.Core.Streaming.PlaybackStates;

namespace WaveMP.Core.Devices.Playbacks;

/// <summary>
/// The queue of the active device as it publishes it.
/// </summary>
/// <param name="Items">The queue in the order it plays, at most <see cref="Validations.DeviceLimits.MaxQueueItems"/>
/// entries (the entries around the current one of a longer queue).</param>
/// <param name="Shuffle">Whether the queue is shuffled.</param>
/// <param name="OriginalOrder">While shuffled: the positions in <paramref name="Items"/> in the order before
/// shuffling (each position once); may be empty. Ignored while not shuffled.</param>
/// <param name="Source">What the list was started from; <c>null</c> for single songs.</param>
/// <param name="WaitingTrackIds">The songs the radio or autoplay of the device chose and keeps waiting below the
/// queue, in the order they play next, at most <see cref="Validations.DeviceLimits.MaxWaitingItems"/>; <c>null</c> or
/// empty while none wait. Ignored while the device plays no radio and autoplay is off.</param>
public sealed record LiveQueueInput(
    IReadOnlyList<PlaybackStateItem> Items,
    bool Shuffle,
    IReadOnlyList<int> OriginalOrder,
    PlaybackSource? Source,
    IReadOnlyList<Guid>? WaitingTrackIds = null);
