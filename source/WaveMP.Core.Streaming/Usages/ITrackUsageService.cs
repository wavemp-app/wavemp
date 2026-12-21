namespace WaveMP.Core.Streaming.Usages;

/// <summary>
/// Which songs are in use on any device right now: playing, streamed or transcoded. Files of such songs must not move.
/// </summary>
public interface ITrackUsageService
{
    /// <summary>
    /// The songs of <paramref name="trackIds"/> that are in use, each with how; a song in use in several ways gets the
    /// first of <see cref="TrackUsageKind"/>.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, TrackUsageKind>> GetUsagesAsync(
        IReadOnlyCollection<Guid> trackIds,
        CancellationToken cancellationToken = default);
}
