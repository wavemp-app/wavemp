namespace WaveMP.Core.Imports.Queues;

/// <summary>
/// One round of the queue of the import pipeline at a time.
/// </summary>
public interface IImportQueueProcessor
{
    /// <summary>
    /// Fails uploads that paused longer than the timeout (their received bytes are deleted) and drops finished
    /// imports whose time in the list ran out.
    /// </summary>
    Task CleanUpAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Takes the next import through the pipeline: an interrupted one first, then the one that waits longest. Returns
    /// <c>false</c> if none waits.
    /// </summary>
    Task<bool> ProcessNextAsync(CancellationToken cancellationToken = default);
}
