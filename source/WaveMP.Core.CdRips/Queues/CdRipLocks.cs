namespace WaveMP.Core.CdRips.Queues;

/// <summary>
/// Lets one request or the worker at a time change a rip, so a WAV file kept at the moment the rip starts or is
/// removed cannot get lost. The rips share a fixed set of locks by their id.
/// </summary>
public sealed class CdRipLocks : IDisposable
{
    private readonly SemaphoreSlim[] _locks = [.. Enumerable.Range(0, 16).Select(_ => new SemaphoreSlim(1, 1))];

    public async Task<IDisposable> EnterAsync(Guid id, CancellationToken cancellationToken)
    {
        SemaphoreSlim semaphore = _locks[(id.GetHashCode() & int.MaxValue) % _locks.Length];
        await semaphore.WaitAsync(cancellationToken);
        return new Releaser(semaphore);
    }

    public void Dispose()
    {
        foreach (SemaphoreSlim semaphore in _locks)
        {
            semaphore.Dispose();
        }
    }

    private sealed class Releaser(SemaphoreSlim semaphore) : IDisposable
    {
        private int _released;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _released, 1) == 0)
            {
                semaphore.Release();
            }
        }
    }
}
