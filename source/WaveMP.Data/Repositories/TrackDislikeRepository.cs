using Microsoft.EntityFrameworkCore;
using WaveMP.Data.Extensions;

namespace WaveMP.Data.Repositories;

internal sealed class TrackDislikeRepository(WaveMpDbContext dbContext) : ITrackDislikeRepository
{
    public Task<bool> AddAsync(
        Guid userId,
        Guid trackId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        DateTimeOffset createdAt = now.ToUniversalTime();
        return dbContext.InUserTransactionAsync(
            userId,
            async token =>
            {
                // The lock keeps a scan from removing the track and a favorite of the same track from being saved
                // until the thumbs down is saved.
                if (!await dbContext.LockTrackReactionAsync(userId, trackId, token))
                {
                    return false;
                }

                await dbContext.Database.ExecuteSqlAsync(
                    $"""
                    INSERT INTO track_dislikes (user_id, track_id, created_at)
                    VALUES ({userId}, {trackId}, {createdAt})
                    ON CONFLICT (user_id, track_id) DO NOTHING
                    """,
                    token);
                await dbContext.Favorites
                    .Where(favorite => favorite.UserId == userId && favorite.TrackId == trackId)
                    .ExecuteDeleteAsync(token);
                return true;
            },
            cancellationToken);
    }

    public async Task<bool> RemoveAsync(Guid userId, Guid trackId, CancellationToken cancellationToken = default)
    {
        if (!await dbContext.Tracks.AnyAsync(track => track.Id == trackId, cancellationToken))
        {
            return false;
        }

        await dbContext.TrackDislikes
            .Where(dislike => dislike.UserId == userId && dislike.TrackId == trackId)
            .ExecuteDeleteAsync(cancellationToken);
        return true;
    }
}
