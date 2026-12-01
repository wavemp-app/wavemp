using WaveMP.Data.Repositories;

namespace WaveMP.Core.Collection.Dislikes;

internal sealed class DislikeService(ITrackDislikeRepository dislikes, TimeProvider timeProvider) : IDislikeService
{
    public async Task<DislikeStatus> AddAsync(
        Guid userId,
        Guid trackId,
        CancellationToken cancellationToken = default)
    {
        bool found = await dislikes.AddAsync(
            userId,
            trackId,
            TruncateToMicroseconds(timeProvider.GetUtcNow()),
            cancellationToken);
        return found ? DislikeStatus.Done : DislikeStatus.NotFound;
    }

    public async Task<DislikeStatus> RemoveAsync(
        Guid userId,
        Guid trackId,
        CancellationToken cancellationToken = default)
    {
        bool found = await dislikes.RemoveAsync(userId, trackId, cancellationToken);
        return found ? DislikeStatus.Done : DislikeStatus.NotFound;
    }

    /// <summary>
    /// PostgreSQL keeps microseconds; times are created with the precision they are read with later.
    /// </summary>
    private static DateTimeOffset TruncateToMicroseconds(DateTimeOffset value)
    {
        return new DateTimeOffset(value.Ticks - (value.Ticks % TimeSpan.TicksPerMicrosecond), value.Offset);
    }
}
