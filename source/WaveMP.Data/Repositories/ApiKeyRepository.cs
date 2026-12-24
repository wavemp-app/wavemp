using Microsoft.EntityFrameworkCore;
using WaveMP.Data.Entities;
using WaveMP.Data.Extensions;
using WaveMP.Data.Queries;

namespace WaveMP.Data.Repositories;

internal sealed class ApiKeyRepository(WaveMpDbContext dbContext) : IApiKeyRepository
{
    public async Task<bool> AddAsync(
        ApiKey key,
        Session session,
        int maxKeysPerUser,
        CancellationToken cancellationToken = default)
    {
        if (key.Id != session.Id || key.UserId != session.UserId)
        {
            throw new ArgumentException("The key and its session must have the same id and user.", nameof(session));
        }

        return await dbContext.InUserTransactionAsync(
            key.UserId,
            async token =>
            {
                // The lock of the user also serializes two keys of the same user created at the same time.
                int count = await dbContext.ApiKeys.CountAsync(stored => stored.UserId == key.UserId, token);
                if (count >= maxKeysPerUser)
                {
                    return false;
                }

                dbContext.Sessions.Add(session);
                dbContext.ApiKeys.Add(key);
                try
                {
                    await dbContext.SaveChangesAsync(token);
                }
                finally
                {
                    dbContext.Entry(key).State = EntityState.Detached;
                    dbContext.Entry(session).State = EntityState.Detached;
                }

                return true;
            },
            cancellationToken);
    }

    public async Task<Page<ApiKey>> ListAsync(
        Guid? userId,
        int offset,
        int limit,
        CancellationToken cancellationToken = default)
    {
        IQueryable<ApiKey> keys = dbContext.ApiKeys.AsNoTracking();
        if (userId is { } owner)
        {
            keys = keys.Where(key => key.UserId == owner);
        }

        int total = await keys.CountAsync(cancellationToken);
        List<ApiKey> items = await keys
            .Include(key => key.User)
            .OrderBy(key => key.User!.NormalizedName)
            .ThenByDescending(key => key.CreatedAt)
            .ThenByDescending(key => key.Id)
            .Skip(offset)
            .Take(limit)
            .ToListAsync(cancellationToken);
        return new Page<ApiKey>(items, offset, limit, total);
    }

    public Task<ApiKey?> FindAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return dbContext.ApiKeys.AsNoTracking()
            .Include(key => key.User)
            .FirstOrDefaultAsync(key => key.Id == id, cancellationToken);
    }

    public Task<ApiKey?> FindByHashAsync(string keyHash, CancellationToken cancellationToken = default)
    {
        return dbContext.ApiKeys.AsNoTracking()
            .Include(key => key.User)
            .FirstOrDefaultAsync(key => key.KeyHash == keyHash, cancellationToken);
    }

    public async Task<bool> DeleteAsync(
        Guid id,
        Guid? userId = null,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Session> sessions = dbContext.Sessions
            .Where(session => session.Id == id && session.ApiKey != null);
        if (userId is { } owner)
        {
            sessions = sessions.Where(session => session.UserId == owner);
        }

        return await sessions.ExecuteDeleteAsync(cancellationToken) > 0;
    }

    public Task TouchAsync(
        Guid id,
        DateTimeOffset usedAt,
        TimeSpan interval,
        CancellationToken cancellationToken = default)
    {
        DateTimeOffset before = usedAt - interval;
        return dbContext.ApiKeys
            .Where(key => key.Id == id && (key.LastUsedAt == null || key.LastUsedAt <= before))
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(key => key.LastUsedAt, usedAt),
                cancellationToken);
    }
}
