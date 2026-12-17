namespace WaveMP.Core.Trash.Files;

/// <summary>
/// Lets only one change of the trash run at a time in the whole service: a move into the trash, a restore, a deletion
/// or a clean-up. So a clean-up never takes a file whose entry is just being written for one of its own.
/// </summary>
internal sealed class TrashLock
{
    private readonly SemaphoreSlim _semaphore = new(1, 1);

    public async Task<IDisposable> EnterAsync(CancellationToken cancellationToken)
    {
        await _semaphore.WaitAsync(cancellationToken);
        return new Release(_semaphore);
    }

    private sealed class Release(SemaphoreSlim semaphore) : IDisposable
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
