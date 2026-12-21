using WaveMP.Core.Streaming.Usages;

namespace WaveMP.Core.Transcoding.Transcodes;

/// <summary>
/// The songs that are being transcoded right now.
/// </summary>
internal sealed class TranscodeTrackUsageSource(ITranscodeManager manager) : ITrackUsageSource
{
    public TrackUsageKind Kind => TrackUsageKind.Transcoding;

    public Task<IReadOnlyCollection<Guid>> ListTracksInUseAsync(CancellationToken cancellationToken = default)
    {
        IReadOnlyCollection<Guid> trackIds = [.. manager.ListJobs().Select(job => job.TrackId).Distinct()];
        return Task.FromResult(trackIds);
    }
}
