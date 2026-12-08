using System.Collections.Concurrent;

namespace WaveMP.Core.StreamingServices.Spotify;

/// <summary>
/// The access tokens of the connected Spotify accounts, in memory only: they live an hour and are issued again from the
/// stored refresh token after a restart. A token belongs to one connection (its id and time), so a new connection
/// never uses the token of an old one. One lock per profile keeps parallel requests from refreshing twice.
/// </summary>
public sealed class SpotifyTokenCache
{
    private readonly ConcurrentDictionary<Guid, Entry> _tokens = new();
    private readonly ConcurrentDictionary<Guid, SemaphoreSlim> _locks = new();

    /// <summary>
    /// The access token of the connection, if one is kept that is valid for at least another minute.
    /// </summary>
    public string? Find(Guid userId, string connectionKey, DateTimeOffset now)
    {
        return _tokens.TryGetValue(userId, out Entry? entry)
            && entry.ConnectionKey == connectionKey
            && entry.ExpiresAt - now > TimeSpan.FromMinutes(1)
            ? entry.AccessToken
            : null;
    }

    public void Store(Guid userId, string connectionKey, string accessToken, DateTimeOffset expiresAt)
    {
        _tokens[userId] = new Entry(connectionKey, accessToken, expiresAt);
    }

    /// <summary>
    /// Forgets the token of the profile, e.g. after Spotify refused it or the profile disconnected.
    /// </summary>
    public void Forget(Guid userId)
    {
        _tokens.TryRemove(userId, out _);
    }

    /// <summary>
    /// The lock of the profile around a refresh.
    /// </summary>
    public SemaphoreSlim LockOf(Guid userId)
    {
        return _locks.GetOrAdd(userId, _ => new SemaphoreSlim(1, 1));
    }

    private sealed record Entry(string ConnectionKey, string AccessToken, DateTimeOffset ExpiresAt);
}
