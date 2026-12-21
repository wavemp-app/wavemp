using Microsoft.Extensions.Options;
using WaveMP.Core.Streaming.Options;

namespace WaveMP.Core.Streaming.Usages;

/// <summary>
/// The songs whose files are being streamed: the host registers every response that sends a file of a song for as long
/// as it is sent (<see cref="Begin"/>). A song counts as streamed while a response runs and for
/// <see cref="StreamingOptions.StreamUsageWindow"/> after the last one ended, since players load a song in several
/// range requests with pauses in between. Kept in memory on this server.
/// </summary>
public sealed class TrackStreamRegistry(IOptions<StreamingOptions> options, TimeProvider timeProvider)
    : ITrackUsageSource
{
    private readonly Lock _lock = new();
    private readonly Dictionary<Guid, StreamState> _streams = [];

    public TrackUsageKind Kind => TrackUsageKind.Streaming;

    /// <summary>
    /// A response starts to send a file of the song; disposing the result ends it.
    /// </summary>
    public IDisposable Begin(Guid trackId)
    {
        lock (_lock)
        {
            if (!_streams.TryGetValue(trackId, out StreamState? state))
            {
                state = new StreamState();
                _streams[trackId] = state;
            }

            state.Open++;
            state.LastUsedAt = timeProvider.GetUtcNow();
        }

        return new StreamLease(this, trackId);
    }

    /// <summary>
    /// Whether a file of the song is being streamed or was within the window.
    /// </summary>
    public bool IsInUse(Guid trackId)
    {
        lock (_lock)
        {
            return _streams.TryGetValue(trackId, out StreamState? state) && IsActive(state, timeProvider.GetUtcNow());
        }
    }

    public Task<IReadOnlyCollection<Guid>> ListTracksInUseAsync(CancellationToken cancellationToken = default)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();
        List<Guid> inUse = [];
        lock (_lock)
        {
            foreach ((Guid trackId, StreamState state) in _streams.ToList())
            {
                if (IsActive(state, now))
                {
                    inUse.Add(trackId);
                }
                else
                {
                    // Forgotten once it is over, so the registry does not grow with every song ever played.
                    _streams.Remove(trackId);
                }
            }
        }

        return Task.FromResult<IReadOnlyCollection<Guid>>(inUse);
    }

    private bool IsActive(StreamState state, DateTimeOffset now)
    {
        return state.Open > 0 || now - state.LastUsedAt < options.Value.StreamUsageWindow;
    }

    private void End(Guid trackId)
    {
        lock (_lock)
        {
            if (!_streams.TryGetValue(trackId, out StreamState? state))
            {
                state = new StreamState();
                _streams[trackId] = state;
            }

            state.Open = Math.Max(0, state.Open - 1);
            state.LastUsedAt = timeProvider.GetUtcNow();
        }
    }

    private sealed class StreamState
    {
        public int Open { get; set; }

        public DateTimeOffset LastUsedAt { get; set; }
    }

    private sealed class StreamLease(TrackStreamRegistry registry, Guid trackId) : IDisposable
    {
        private int _disposed;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
            {
                registry.End(trackId);
            }
        }
    }
}
