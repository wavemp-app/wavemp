using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

namespace WaveMP.Service.ApiKeys;

/// <summary>
/// Limits the wrong API keys per client: after <see cref="MaxFailures"/> wrong keys within <see cref="Window"/>, the
/// requests of the client with the header <see cref="ApiKeyDefaults.HeaderName"/> are refused with 429 until the
/// window ends (see <see cref="ApiKeyFailureLimitMiddleware"/>), without a lookup in the database. Clients are told
/// apart by their address, IPv6 addresses by their network (/64), because one connection to the internet usually has a
/// whole network. Logs a warning when a client is limited and, at most once per window, a summary of the wrong keys
/// (see <see cref="WriteSummary"/>), so the admin sees attempts to guess keys although single wrong keys are not
/// logged.
/// <para>
/// Clients that share an address (behind NAT or a reverse proxy that is not trusted) share the limit as well. So that
/// the wrong keys of one of them do not lock out the tools of the others, a key that was valid within
/// <see cref="KeyMemory"/> is still let through while its address is limited (see <see cref="RecordSuccess"/>). Only
/// the keys themselves are remembered, as a keyed hash with a secret of this process, never which address used them;
/// a guessed key is not among them, so guessing still costs no lookup in the database.
/// </para>
/// </summary>
public sealed class ApiKeyFailureLimiter(TimeProvider timeProvider, ILogger<ApiKeyFailureLimiter> logger)
{
    /// <summary>
    /// Wrong keys of a client within <see cref="Window"/> after which its requests with a key are refused.
    /// </summary>
    public const int MaxFailures = 20;

    /// <summary>
    /// Most clients that are counted on their own, so many addresses cannot fill the memory. Wrong keys of further
    /// clients only go into the summary until the windows of the others end; those clients are never limited, so
    /// wrong keys from many addresses cannot lock out the clients that are not counted.
    /// </summary>
    internal const int MaxClients = 10_000;

    /// <summary>
    /// Most valid keys that are remembered, so the memory stays small; a valid key beyond them is refused like any
    /// other while its address is limited.
    /// </summary>
    internal const int MaxRememberedKeys = 10_000;

    private readonly Lock _lock = new();
    private readonly Dictionary<IPAddress, Attempts> _clients = [];
    private readonly HashSet<IPAddress> _failedClients = [];
    private readonly Dictionary<UInt128, DateTimeOffset> _validKeys = [];
    private readonly byte[] _keySecret = RandomNumberGenerator.GetBytes(32);
    private int _failures;
    private int _refused;

    /// <summary>
    /// The window in which the wrong keys of a client are counted, also the longest wait of a limited client and the
    /// interval of the summary.
    /// </summary>
    public static TimeSpan Window { get; } = TimeSpan.FromMinutes(1);

    /// <summary>
    /// How long after its last successful use a key is still let through while its address is limited, long enough
    /// for tools that run once a day.
    /// </summary>
    public static TimeSpan KeyMemory { get; } = TimeSpan.FromDays(1);

    /// <summary>
    /// How long the requests of the client with the key are still refused, or <c>null</c> if they are not: also
    /// <c>null</c> while the client is limited if the key was valid within <see cref="KeyMemory"/>. A refused request
    /// is counted for the summary.
    /// </summary>
    /// <param name="client">The address of the client.</param>
    /// <param name="presentedKey">The key the request presents, or <c>null</c> if it has no single key.</param>
    public TimeSpan? RetryAfter(IPAddress? client, string? presentedKey = null)
    {
        IPAddress key = Partition(client);
        DateTimeOffset now = timeProvider.GetUtcNow();
        lock (_lock)
        {
            if (!_clients.TryGetValue(key, out Attempts? attempts) || attempts.Failures < MaxFailures)
            {
                return null;
            }

            TimeSpan wait = attempts.Start + Window - now;
            if (wait <= TimeSpan.Zero)
            {
                _clients.Remove(key);
                return null;
            }

            if (presentedKey is not null
                && _validKeys.TryGetValue(Digest(presentedKey), out DateTimeOffset validUntil)
                && validUntil > now)
            {
                return null;
            }

            _refused++;
            return wait;
        }
    }

    /// <summary>
    /// Remembers a key that was valid, so it is let through for <see cref="KeyMemory"/> after this use while its
    /// address is limited.
    /// </summary>
    public void RecordSuccess(string presentedKey)
    {
        UInt128 digest = Digest(presentedKey);
        DateTimeOffset now = timeProvider.GetUtcNow();
        lock (_lock)
        {
            if (!_validKeys.ContainsKey(digest) && _validKeys.Count >= MaxRememberedKeys)
            {
                RemoveForgottenKeys(now);
                if (_validKeys.Count >= MaxRememberedKeys)
                {
                    return;
                }
            }

            _validKeys[digest] = now + KeyMemory;
        }
    }

    /// <summary>
    /// Counts a wrong key of the client and forgets the key if it was valid before (e.g. it was revoked since).
    /// </summary>
    /// <param name="client">The address of the client.</param>
    /// <param name="presentedKey">The key the request presented, or <c>null</c> if it had no single key.</param>
    public void RecordFailure(IPAddress? client, string? presentedKey = null)
    {
        IPAddress key = Partition(client);
        UInt128? digest = presentedKey is null ? null : Digest(presentedKey);
        DateTimeOffset now = timeProvider.GetUtcNow();
        DateTimeOffset? limitedUntil = null;
        lock (_lock)
        {
            if (digest is { } forgotten)
            {
                _validKeys.Remove(forgotten);
            }

            _failures++;
            if (_failedClients.Count < MaxClients)
            {
                _failedClients.Add(key);
            }

            if (!_clients.ContainsKey(key) && _clients.Count >= MaxClients)
            {
                RemoveEnded(now);
                if (_clients.Count >= MaxClients)
                {
                    // A client beyond the clients counted on their own only goes into the summary.
                    return;
                }
            }

            if (!_clients.TryGetValue(key, out Attempts? attempts) || attempts.Start + Window <= now)
            {
                attempts = new Attempts(now);
                _clients[key] = attempts;
            }

            attempts.Failures++;
            if (attempts.Failures == MaxFailures)
            {
                limitedUntil = attempts.Start + Window;
            }
        }

        if (limitedUntil is { } until)
        {
            logger.LogWarning(
                "{Failures} wrong API keys from {Client} within {Window}: its requests with an API key are refused "
                    + "until {Until}",
                MaxFailures,
                Describe(key),
                Window,
                until);
        }
    }

    /// <summary>
    /// Logs how many wrong keys came from how many clients and how many requests were refused since the last summary,
    /// if there were any, and forgets the counts of ended windows. Called once per <see cref="Window"/> by
    /// <see cref="ApiKeyFailureSummary"/>.
    /// </summary>
    public void WriteSummary()
    {
        int failures;
        int clients;
        int refused;
        lock (_lock)
        {
            failures = _failures;
            clients = _failedClients.Count;
            refused = _refused;
            _failures = 0;
            _refused = 0;
            _failedClients.Clear();
            DateTimeOffset now = timeProvider.GetUtcNow();
            RemoveEnded(now);
            RemoveForgottenKeys(now);
        }

        if (failures > 0 || refused > 0)
        {
            logger.LogWarning(
                "{Failures} requests with a wrong API key from {Clients} clients and {Refused} refused requests of "
                    + "limited clients in the last {Window}",
                failures,
                clients,
                refused,
                Window);
        }
    }

    /// <summary>
    /// The client a count belongs to: its IPv4 address, the /64 network of its IPv6 address, or one shared count for
    /// requests without an address.
    /// </summary>
    internal static IPAddress Partition(IPAddress? client)
    {
        if (client is null)
        {
            return IPAddress.None;
        }

        if (client.IsIPv4MappedToIPv6)
        {
            return client.MapToIPv4();
        }

        if (client.AddressFamily != AddressFamily.InterNetworkV6)
        {
            return client;
        }

        byte[] bytes = client.GetAddressBytes();
        Array.Clear(bytes, 8, 8);
        return new IPAddress(bytes);
    }

    private static string Describe(IPAddress key)
    {
        if (key.Equals(IPAddress.None))
        {
            return "clients without a known address";
        }

        return key.AddressFamily == AddressFamily.InterNetworkV6
            ? string.Create(CultureInfo.InvariantCulture, $"{key}/64")
            : key.ToString();
    }

    private void RemoveEnded(DateTimeOffset now)
    {
        foreach ((IPAddress key, Attempts attempts) in _clients)
        {
            if (attempts.Start + Window <= now)
            {
                _clients.Remove(key);
            }
        }
    }

    private void RemoveForgottenKeys(DateTimeOffset now)
    {
        foreach ((UInt128 digest, DateTimeOffset validUntil) in _validKeys)
        {
            if (validUntil <= now)
            {
                _validKeys.Remove(digest);
            }
        }
    }

    /// <summary>
    /// The first 128 bits of the HMAC-SHA256 of the key with the secret of this process: enough to tell keys apart,
    /// and useless outside of it.
    /// </summary>
    private UInt128 Digest(string presentedKey)
    {
        Span<byte> hash = stackalloc byte[HMACSHA256.HashSizeInBytes];
        HMACSHA256.HashData(_keySecret, Encoding.UTF8.GetBytes(presentedKey), hash);
        return BitConverter.ToUInt128(hash[..16]);
    }

    private sealed class Attempts(DateTimeOffset start)
    {
        public DateTimeOffset Start { get; } = start;

        public int Failures { get; set; }
    }
}
