using System.Globalization;
using System.Net;
using System.Net.Sockets;

namespace WaveMP.Service.ApiKeys;

/// <summary>
/// Limits the wrong API keys per client: after <see cref="MaxFailures"/> wrong keys within <see cref="Window"/>, the
/// requests of the client with the header <see cref="ApiKeyDefaults.HeaderName"/> are refused with 429 until the
/// window ends (see <see cref="ApiKeyFailureLimitMiddleware"/>), without a lookup in the database. Clients are told
/// apart by their address, IPv6 addresses by their network (/64), because one connection to the internet usually has a
/// whole network. Logs a warning when a client is limited and, at most once per window, a summary of the wrong keys
/// (see <see cref="WriteSummary"/>), so the admin sees attempts to guess keys although single wrong keys are not
/// logged.
/// </summary>
public sealed class ApiKeyFailureLimiter(TimeProvider timeProvider, ILogger<ApiKeyFailureLimiter> logger)
{
    /// <summary>
    /// Wrong keys of a client within <see cref="Window"/> after which its requests with a key are refused.
    /// </summary>
    public const int MaxFailures = 20;

    /// <summary>
    /// Most clients that are counted on their own; further clients share one count until the windows of the others
    /// end, so many addresses cannot fill the memory.
    /// </summary>
    internal const int MaxClients = 10_000;

    private readonly Lock _lock = new();
    private readonly Dictionary<IPAddress, Attempts> _clients = [];
    private readonly HashSet<IPAddress> _failedClients = [];
    private int _failures;
    private int _refused;

    /// <summary>
    /// The window in which the wrong keys of a client are counted, also the longest wait of a limited client and the
    /// interval of the summary.
    /// </summary>
    public static TimeSpan Window { get; } = TimeSpan.FromMinutes(1);

    /// <summary>
    /// How long the requests of the client with a key are still refused, or <c>null</c> if they are not. A refused
    /// request is counted for the summary.
    /// </summary>
    public TimeSpan? RetryAfter(IPAddress? client)
    {
        IPAddress key = Partition(client);
        DateTimeOffset now = timeProvider.GetUtcNow();
        lock (_lock)
        {
            if (!_clients.TryGetValue(key, out Attempts? attempts) && _clients.Count >= MaxClients)
            {
                // A client beyond the clients counted on their own shares the count of the others.
                key = IPAddress.None;
                _clients.TryGetValue(key, out attempts);
            }

            if (attempts is null || attempts.Failures < MaxFailures)
            {
                return null;
            }

            TimeSpan wait = attempts.Start + Window - now;
            if (wait <= TimeSpan.Zero)
            {
                _clients.Remove(key);
                return null;
            }

            _refused++;
            return wait;
        }
    }

    /// <summary>
    /// Counts a wrong key of the client.
    /// </summary>
    public void RecordFailure(IPAddress? client)
    {
        IPAddress key = Partition(client);
        DateTimeOffset now = timeProvider.GetUtcNow();
        DateTimeOffset? limitedUntil = null;
        lock (_lock)
        {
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
                    key = IPAddress.None;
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
            RemoveEnded(timeProvider.GetUtcNow());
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
            return "clients without a known address or beyond the clients counted on their own";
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

    private sealed class Attempts(DateTimeOffset start)
    {
        public DateTimeOffset Start { get; } = start;

        public int Failures { get; set; }
    }
}
