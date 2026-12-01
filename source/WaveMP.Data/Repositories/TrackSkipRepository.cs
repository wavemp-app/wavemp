using Microsoft.EntityFrameworkCore;
using WaveMP.Data.Entities;
using WaveMP.Data.Extensions;

namespace WaveMP.Data.Repositories;

internal sealed class TrackSkipRepository(WaveMpDbContext dbContext) : ITrackSkipRepository
{
    public Task<bool> AddAsync(TrackSkip skip, CancellationToken cancellationToken = default)
    {
        return dbContext.InUserTransactionAsync(
            skip.UserId,
            async token =>
            {
                if (!await dbContext.LockTrackAsync(skip.TrackId, token))
                {
                    // A scan removed the track in the meantime.
                    return false;
                }

                dbContext.TrackSkips.Add(skip);
                try
                {
                    await dbContext.SaveChangesAsync(token);
                }
                finally
                {
                    dbContext.Entry(skip).State = EntityState.Detached;
                }

                return true;
            },
            cancellationToken);
    }
}
