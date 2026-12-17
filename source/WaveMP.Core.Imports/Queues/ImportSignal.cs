namespace WaveMP.Core.Imports.Queues;

/// <summary>
/// Wakes the import pipeline when a file is complete and waits for it.
/// </summary>
public sealed class ImportSignal : IDisposable
{
    private readonly SemaphoreSlim _semaphore = new(0, 1);

    public void Notify()
    {
        try
        {
            _semaphore.Release();
        }
        catch (SemaphoreFullException)
        {
            // Already signaled.
        }
    }

    /// <summary>
    /// Waits for the next signal, at most <paramref name="timeout"/>. Returns <c>true</c> if signaled.
    /// </summary>
    public Task<bool> WaitAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        return _semaphore.WaitAsync(timeout, cancellationToken);
    }

    public void Dispose()
    {
        _semaphore.Dispose();
    }
}
