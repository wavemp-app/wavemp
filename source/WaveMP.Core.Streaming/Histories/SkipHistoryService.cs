using Microsoft.Extensions.Options;
using WaveMP.Core.Streaming.Options;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Streaming.Histories;

internal sealed class SkipHistoryService(
    ITrackSkipRepository skips,
    TimeProvider timeProvider,
    IOptions<StreamingOptions> options) : ISkipHistoryService
{
    public async Task<SkipStatus> RecordAsync(
        Guid userId,
        Guid trackId,
        DateTimeOffset? skippedAt,
        CancellationToken cancellationToken = default)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();
        DateTimeOffset time = skippedAt?.ToUniversalTime() ?? now;
        StreamingOptions settings = options.Value;
        if (time > now + settings.MaxClockSkew || time < now - settings.HistoryMaxAge)
        {
            return SkipStatus.InvalidSkippedAt;
        }

        TrackSkip skip = new()
        {
            Id = Guid.CreateVersion7(now),
            UserId = userId,
            TrackId = trackId,
            SkippedAt = time,
        };
        return await skips.AddAsync(skip, cancellationToken) ? SkipStatus.Created : SkipStatus.TrackNotFound;
    }
}
