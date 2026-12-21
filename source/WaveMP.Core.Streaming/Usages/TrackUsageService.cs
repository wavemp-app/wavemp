namespace WaveMP.Core.Streaming.Usages;

internal sealed class TrackUsageService(IEnumerable<ITrackUsageSource> sources) : ITrackUsageService
{
    public async Task<IReadOnlyDictionary<Guid, TrackUsageKind>> GetUsagesAsync(
        IReadOnlyCollection<Guid> trackIds,
        CancellationToken cancellationToken = default)
    {
        Dictionary<Guid, TrackUsageKind> usages = [];
        if (trackIds.Count == 0)
        {
            return usages;
        }

        HashSet<Guid> wanted = [.. trackIds];
        foreach (ITrackUsageSource source in sources.OrderBy(source => source.Kind))
        {
            foreach (Guid trackId in await source.ListTracksInUseAsync(cancellationToken))
            {
                if (wanted.Contains(trackId))
                {
                    usages.TryAdd(trackId, source.Kind);
                }
            }
        }

        return usages;
    }
}
