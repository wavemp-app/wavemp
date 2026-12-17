namespace WaveMP.Core.Imports.Files;

/// <summary>
/// Lets one request at a time write a part of an upload, so two parts sent at once cannot both pass the check of the
/// offset. The imports share a fixed set of locks by their id.
/// </summary>
public sealed class ImportUploadLocks : IDisposable
{
    private readonly SemaphoreSlim[] _locks = [.. Enumerable.Range(0, 64).Select(_ => new SemaphoreSlim(1, 1))];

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
