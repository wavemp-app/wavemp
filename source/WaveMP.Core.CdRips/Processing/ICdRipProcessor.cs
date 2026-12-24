namespace WaveMP.Core.CdRips.Processing;

/// <summary>
/// Works on the queue of the ripped CDs: looks each disc up, encodes its tracks to FLAC with their tags and hands them
/// to the import pipeline; once their imports ended, makes the front cover of the release the picture of the album, if
/// it has none, and ends the rip. Each step is written before it happens, so a rip interrupted by a restart goes on
/// where it stopped.
/// </summary>
public interface ICdRipProcessor
{
    /// <summary>
    /// Fails uploads that waited too long and removes old entries.
    /// </summary>
    Task CleanUpAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Processes the next rip: an interrupted one first, then the one that waits longest. Returns <c>false</c> if no
    /// rip waits.
    /// </summary>
    Task<bool> ProcessNextAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Takes a rip that waits or was interrupted through all its steps up to the import pipeline. Nothing happens for
    /// other rips.
    /// </summary>
    Task ProcessAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ends the rips whose tracks all left the import pipeline. Returns whether rips still wait for their imports.
    /// </summary>
    Task<bool> FinishImportedAsync(CancellationToken cancellationToken = default);
}
