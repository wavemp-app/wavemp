namespace WaveMP.Core.StreamingServices.Authorizations;

/// <summary>
/// The sign-ins at a service that profiles started and that have not come back yet, in the memory of the server: each
/// is kept by the nonce of its <c>state</c> until its answer comes back once or it expires, so a state works only once
/// and only within <paramref name="lifetime"/>. A restart of the server forgets them; the profile then starts the
/// sign-in again. The number is bounded: a profile keeps its newest sign-ins, the server its newest overall.
/// </summary>
/// <param name="timeProvider">The clock.</param>
/// <param name="lifetime">How long a sign-in may take, from the start to the answer of the service.</param>
internal sealed class PendingAuthorizations(TimeProvider timeProvider, TimeSpan lifetime)
{
    /// <summary>
    /// The most sign-ins of one profile that wait at the same time.
    /// </summary>
    public const int MaxPerProfile = 10;

    /// <summary>
    /// The most sign-ins of all profiles that wait at the same time.
    /// </summary>
    public const int MaxPending = 10_000;

    private readonly Lock _lock = new();
    private readonly Dictionary<string, Pending> _pending = new(StringComparer.Ordinal);
    private long _started;

    /// <summary>
    /// The number of sign-ins that wait, the expired ones included until the next start.
    /// </summary>
    public int Count
    {
        get
        {
            lock (_lock)
            {
                return _pending.Count;
            }
        }
    }

    /// <summary>
    /// Remembers a sign-in the profile starts, with the PKCE verifier of the code exchange if the service uses one.
    /// </summary>
    public void Add(string nonce, Guid userId, string? verifier)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();
        lock (_lock)
        {
            Remove(_pending.Values.Where(pending => IsExpired(pending, now)));
            Pending[] ofProfile = [.. _pending.Values.Where(pending => pending.UserId == userId)];
            Remove(ofProfile.OrderBy(pending => pending.Number).Take(ofProfile.Length + 1 - MaxPerProfile));
            Remove(_pending.Values.OrderBy(pending => pending.Number).Take(_pending.Count + 1 - MaxPending));
            _pending[nonce] = new Pending(nonce, userId, verifier, now, _started++);
        }
    }

    /// <summary>
    /// Takes the sign-in of the nonce for its answer: <c>true</c> with its verifier once, <c>false</c> if it is unknown
    /// (also after a restart), was taken already, expired or belongs to another profile. A sign-in of another profile
    /// stays for that profile.
    /// </summary>
    public bool TryTake(string nonce, Guid userId, out string? verifier)
    {
        verifier = null;
        lock (_lock)
        {
            if (!_pending.TryGetValue(nonce, out Pending? pending) || pending.UserId != userId)
            {
                return false;
            }

            _pending.Remove(nonce);
            if (IsExpired(pending, timeProvider.GetUtcNow()))
            {
                return false;
            }

            verifier = pending.Verifier;
            return true;
        }
    }

    private bool IsExpired(Pending pending, DateTimeOffset now)
    {
        return now - pending.StartedAt > lifetime;
    }

    private void Remove(IEnumerable<Pending> pendings)
    {
        foreach (Pending pending in pendings.ToArray())
        {
            _pending.Remove(pending.Nonce);
        }
    }

    /// <summary>
    /// A sign-in that waits; <paramref name="number"/> counts the starts, so the oldest are found.
    /// </summary>
    private sealed class Pending(string nonce, Guid userId, string? verifier, DateTimeOffset startedAt, long number)
    {
        public string Nonce { get; } = nonce;

        public Guid UserId { get; } = userId;

        public string? Verifier { get; } = verifier;

        public DateTimeOffset StartedAt { get; } = startedAt;

        public long Number { get; } = number;
    }
}
