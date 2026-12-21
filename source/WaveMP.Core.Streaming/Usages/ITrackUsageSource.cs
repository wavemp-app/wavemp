namespace WaveMP.Core.Streaming.Usages;

/// <summary>
/// One place that knows which songs are in use: the devices, the streams or the transcodes. Registered in the
/// container; <see cref="ITrackUsageService"/> asks all of them.
/// </summary>
public interface ITrackUsageSource
{
    /// <summary>
    /// How the songs of this source are used.
    /// </summary>
    TrackUsageKind Kind { get; }

    /// <summary>
    /// The songs in use right now.
    /// </summary>
    Task<IReadOnlyCollection<Guid>> ListTracksInUseAsync(CancellationToken cancellationToken = default);
}
