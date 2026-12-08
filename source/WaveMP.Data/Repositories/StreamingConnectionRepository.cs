using Microsoft.EntityFrameworkCore;
using WaveMP.Data.Entities;
using WaveMP.Data.Extensions;

namespace WaveMP.Data.Repositories;

internal sealed class StreamingConnectionRepository(WaveMpDbContext dbContext) : IStreamingConnectionRepository
{
    public Task<StreamingConnection?> FindAsync(
        Guid userId,
        StreamingService service,
        CancellationToken cancellationToken = default)
    {
        return dbContext.StreamingConnections.AsNoTracking()
            .FirstOrDefaultAsync(
                connection => connection.UserId == userId && connection.Service == service,
                cancellationToken);
    }

    public Task<StreamingConnection> SaveAsync(
        StreamingConnection connection,
        CancellationToken cancellationToken = default)
    {
        return dbContext.InUserTransactionAsync(
            connection.UserId,
            async token =>
            {
                // The lock of the profile also serializes two connections to the same service at the same time.
                StreamingConnection? existing = await dbContext.StreamingConnections
                    .FirstOrDefaultAsync(
                        stored => stored.UserId == connection.UserId && stored.Service == connection.Service,
                        token);
                StreamingConnection saved;
                if (existing is null)
                {
                    saved = new StreamingConnection
                    {
                        Id = connection.Id == Guid.Empty ? Guid.CreateVersion7() : connection.Id,
                        UserId = connection.UserId,
                        Service = connection.Service,
                        AccountName = connection.AccountName,
                        Premium = connection.Premium,
                        ProtectedCredential = connection.ProtectedCredential,
                        Status = connection.Status,
                        ConnectedAt = connection.ConnectedAt,
                    };
                    dbContext.StreamingConnections.Add(saved);
                }
                else
                {
                    existing.AccountName = connection.AccountName;
                    existing.Premium = connection.Premium;
                    existing.ProtectedCredential = connection.ProtectedCredential;
                    existing.Status = connection.Status;
                    existing.ConnectedAt = connection.ConnectedAt;
                    saved = existing;
                }

                try
                {
                    await dbContext.SaveChangesAsync(token);
                }
                finally
                {
                    dbContext.Entry(saved).State = EntityState.Detached;
                }

                return saved;
            },
            cancellationToken);
    }

    public async Task<bool> DeleteAsync(
        Guid userId,
        StreamingService service,
        CancellationToken cancellationToken = default)
    {
        int deleted = await dbContext.StreamingConnections
            .Where(connection => connection.UserId == userId && connection.Service == service)
            .ExecuteDeleteAsync(cancellationToken);
        return deleted > 0;
    }

    public Task SetStatusAsync(
        Guid connectionId,
        StreamingConnectionStatus status,
        CancellationToken cancellationToken = default)
    {
        return dbContext.StreamingConnections
            .Where(connection => connection.Id == connectionId)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(connection => connection.Status, status),
                cancellationToken);
    }

    public Task SetCredentialAsync(
        Guid connectionId,
        string protectedCredential,
        CancellationToken cancellationToken = default)
    {
        return dbContext.StreamingConnections
            .Where(connection => connection.Id == connectionId)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(connection => connection.ProtectedCredential, protectedCredential),
                cancellationToken);
    }

    public Task SetAccountAsync(
        Guid connectionId,
        string accountName,
        bool premium,
        CancellationToken cancellationToken = default)
    {
        return dbContext.StreamingConnections
            .Where(connection => connection.Id == connectionId)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(connection => connection.AccountName, accountName)
                    .SetProperty(connection => connection.Premium, premium)
                    .SetProperty(connection => connection.Status, StreamingConnectionStatus.Active),
                cancellationToken);
    }
}
