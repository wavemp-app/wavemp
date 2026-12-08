using WaveMP.Data.Entities;

namespace WaveMP.Data.Repositories;

/// <summary>
/// Access to the connections of the profiles to streaming services (<see cref="StreamingConnection"/>). Every method
/// only reads or changes the connection of the profile it names. Nothing is tracked.
/// </summary>
public interface IStreamingConnectionRepository
{
    /// <summary>
    /// The connection of the profile to the service, or <c>null</c> if there is none.
    /// </summary>
    Task<StreamingConnection?> FindAsync(
        Guid userId,
        StreamingService service,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Saves the connection of the profile to its service. An existing connection to the same service keeps its id
    /// and takes over account, subscription, credentials, status and time of the new one. Returns the stored
    /// connection.
    /// </summary>
    /// <exception cref="UserNotFoundException">The profile does not exist (any more).</exception>
    Task<StreamingConnection> SaveAsync(
        StreamingConnection connection,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes the connection of the profile to the service. Returns <c>false</c> if there is none.
    /// </summary>
    Task<bool> DeleteAsync(Guid userId, StreamingService service, CancellationToken cancellationToken = default);

    /// <summary>
    /// Changes the status of a connection; nothing happens if it no longer exists.
    /// </summary>
    Task SetStatusAsync(
        Guid connectionId,
        StreamingConnectionStatus status,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Replaces the encrypted credentials of a connection, e.g. after the service issued a new refresh token; nothing
    /// happens if it no longer exists.
    /// </summary>
    Task SetCredentialAsync(
        Guid connectionId,
        string protectedCredential,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Records the account as the service reported it in a test and marks the connection as working; nothing happens
    /// if it no longer exists.
    /// </summary>
    Task SetAccountAsync(
        Guid connectionId,
        string accountName,
        bool premium,
        CancellationToken cancellationToken = default);
}
