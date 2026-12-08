using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.StreamingServices.Tests.Fakes;

/// <summary>
/// Keeps the connections in memory with the rules of the database: one connection per profile and service.
/// </summary>
internal sealed class InMemoryStreamingConnectionRepository : IStreamingConnectionRepository
{
    private readonly List<StreamingConnection> _connections = [];

    public IReadOnlyList<StreamingConnection> Stored => _connections;

    public Task<StreamingConnection?> FindAsync(
        Guid userId,
        StreamingService service,
        CancellationToken cancellationToken = default)
    {
        StreamingConnection? found = _connections.FirstOrDefault(
            connection => connection.UserId == userId && connection.Service == service);
        return Task.FromResult(found is null ? null : Copy(found));
    }

    public Task<StreamingConnection> SaveAsync(
        StreamingConnection connection,
        CancellationToken cancellationToken = default)
    {
        StreamingConnection saved = Copy(connection);
        int index = _connections.FindIndex(
            stored => stored.UserId == connection.UserId && stored.Service == connection.Service);
        if (index >= 0)
        {
            saved.Id = _connections[index].Id;
            _connections[index] = saved;
        }
        else
        {
            _connections.Add(saved);
        }

        return Task.FromResult(Copy(saved));
    }

    public Task<bool> DeleteAsync(
        Guid userId,
        StreamingService service,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(_connections.RemoveAll(
            connection => connection.UserId == userId && connection.Service == service) > 0);
    }

    public Task SetStatusAsync(
        Guid connectionId,
        StreamingConnectionStatus status,
        CancellationToken cancellationToken = default)
    {
        Change(connectionId, connection => connection.Status = status);
        return Task.CompletedTask;
    }

    public Task SetCredentialAsync(
        Guid connectionId,
        string protectedCredential,
        CancellationToken cancellationToken = default)
    {
        Change(connectionId, connection => connection.ProtectedCredential = protectedCredential);
        return Task.CompletedTask;
    }

    public Task SetAccountAsync(
        Guid connectionId,
        string accountName,
        bool premium,
        CancellationToken cancellationToken = default)
    {
        Change(connectionId, connection =>
        {
            connection.AccountName = accountName;
            connection.Premium = premium;
            connection.Status = StreamingConnectionStatus.Active;
        });
        return Task.CompletedTask;
    }

    private void Change(Guid connectionId, Action<StreamingConnection> change)
    {
        foreach (StreamingConnection connection in _connections.Where(stored => stored.Id == connectionId))
        {
            change(connection);
        }
    }

    private static StreamingConnection Copy(StreamingConnection connection)
    {
        return new StreamingConnection
        {
            Id = connection.Id,
            UserId = connection.UserId,
            Service = connection.Service,
            AccountName = connection.AccountName,
            Premium = connection.Premium,
            ProtectedCredential = connection.ProtectedCredential,
            Status = connection.Status,
            ConnectedAt = connection.ConnectedAt,
        };
    }
}
