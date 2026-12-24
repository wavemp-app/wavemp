using WaveMP.Data.Entities;
using WaveMP.Data.Queries;

namespace WaveMP.Data.Repositories;

/// <summary>
/// Access to the personal API keys of the profiles. Keys are read with their user; nothing is tracked.
/// </summary>
public interface IApiKeyRepository
{
    /// <summary>
    /// Adds a key together with its session (same id), unless the user already has
    /// <paramref name="maxKeysPerUser"/> keys; returns <c>false</c> then and adds nothing. A deletion of the user at
    /// the same time waits until the key is saved and then removes it as well.
    /// </summary>
    /// <exception cref="UserNotFoundException">The user of the key does not exist.</exception>
    Task<bool> AddAsync(
        ApiKey key,
        Session session,
        int maxKeysPerUser,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// One page of the keys of the user, or of all users without <paramref name="userId"/>: by name of the profile,
    /// then the newest first.
    /// </summary>
    Task<Page<ApiKey>> ListAsync(
        Guid? userId,
        int offset,
        int limit,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The key with the id, with its user; <c>null</c> if there is none.
    /// </summary>
    Task<ApiKey?> FindAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// The key whose hash is <paramref name="keyHash"/>, with its user; <c>null</c> if there is none.
    /// </summary>
    Task<ApiKey?> FindByHashAsync(string keyHash, CancellationToken cancellationToken = default);

    /// <summary>
    /// Revokes a key: deletes its session and with it the key. Only a key of <paramref name="userId"/> if it is given.
    /// Returns <c>false</c> if there is no such key.
    /// </summary>
    Task<bool> DeleteAsync(Guid id, Guid? userId = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Records that the key was used at <paramref name="usedAt"/>, unless its last use was recorded less than
    /// <paramref name="interval"/> before; a key in use is not written on every request.
    /// </summary>
    Task TouchAsync(
        Guid id,
        DateTimeOffset usedAt,
        TimeSpan interval,
        CancellationToken cancellationToken = default);
}
