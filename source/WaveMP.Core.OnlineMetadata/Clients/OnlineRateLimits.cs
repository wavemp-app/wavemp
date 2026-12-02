namespace WaveMP.Core.OnlineMetadata.Clients;

/// <summary>
/// The hosts that limit the requests of WaveMP at the moment. When a service answers that it gets too many requests
/// (HTTP 429, or 503 as MusicBrainz does) and WaveMP gives up, its host is blocked for the wait the service named
/// (Retry-After), otherwise for a wait that doubles with every further limit in a row. Until then, no request is sent
/// to the host; the sender answers <see cref="OnlineStatus.RateLimited"/> at once. Asking again before the named time
/// would only prolong the limit. An answer of the host that is not a limit ends the series. Shared by all requests of
/// the service (one instance per sender), kept in memory only.
/// </summary>
internal sealed class OnlineRateLimits(TimeProvider timeProvider)
{
    private readonly Lock _lock = new();
    private readonly Dictionary<string, Entry> _hosts = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// How long the host of <paramref name="url"/> is still blocked; <c>null</c> if it may be asked.
    /// </summary>
    public TimeSpan? Remaining(Uri url)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();
        lock (_lock)
        {
            return _hosts.TryGetValue(KeyOf(url), out Entry? entry) && entry.Until > now ? entry.Until - now : null;
        }
    }

    /// <summary>
    /// Blocks the host of <paramref name="url"/> after it limited a request, and returns for how long: the wait the
    /// service named, otherwise <paramref name="wait"/> doubled for every limit in a row before; never longer than
    /// <paramref name="maxWait"/>.
    /// </summary>
    public TimeSpan Block(Uri url, TimeSpan? retryAfter, TimeSpan wait, TimeSpan maxWait)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();
        lock (_lock)
        {
            int strikes = _hosts.TryGetValue(KeyOf(url), out Entry? previous) ? previous.Strikes + 1 : 1;
            TimeSpan blocked = retryAfter is { } named && named > TimeSpan.Zero
                ? named
                : wait * Math.Pow(2, Math.Min(strikes - 1, 16));
            if (blocked > maxWait)
            {
                blocked = maxWait;
            }

            _hosts[KeyOf(url)] = new Entry(now + blocked, strikes);
            return blocked;
        }
    }

    /// <summary>
    /// The host of <paramref name="url"/> answered without a limit: the next limit starts with the shortest wait.
    /// </summary>
    public void Clear(Uri url)
    {
        lock (_lock)
        {
            _hosts.Remove(KeyOf(url));
        }
    }

    private static string KeyOf(Uri url)
    {
        return url.Scheme + "://" + url.IdnHost.TrimEnd('.') + ":" + url.Port.ToString(
            System.Globalization.CultureInfo.InvariantCulture);
    }

    private sealed record Entry(DateTimeOffset Until, int Strikes);
}
