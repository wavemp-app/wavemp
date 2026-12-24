using WaveMP.Data.Entities;

namespace WaveMP.Data.Repositories;

/// <summary>
/// Access to the sessions of the profiles.
/// </summary>
public interface ISessionRepository
{
    /// <summary>
    /// Adds a session. A deletion of its user at the same time waits until the session is saved and then removes it
    /// as well.
    /// </summary>
    /// <exception cref="UserNotFoundException">The user of the session does not exist.</exception>
    Task AddAsync(Session session, CancellationToken cancellationToken = default);

    /// <summary>
    /// Finds a session that has not expired at <paramref name="now"/>, with its user and, for the session of an API
    /// key, the key. Nothing is tracked.
    /// </summary>
    Task<Session?> FindActiveAsync(Guid sessionId, DateTimeOffset now, CancellationToken cancellationToken = default);

    Task DeleteAsync(Guid sessionId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes all sessions of profile selections of the user except <paramref name="exceptSessionId"/> and returns
    /// their number, e.g. after the PIN of the profile changed. The sessions of API keys stay: a key ends only when it
    /// is revoked.
    /// </summary>
    Task<int> DeleteForUserAsync(
        Guid userId,
        Guid? exceptSessionId = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes all sessions that have expired at <paramref name="now"/> and returns their number.
    /// </summary>
    Task<int> DeleteExpiredAsync(DateTimeOffset now, CancellationToken cancellationToken = default);
}
