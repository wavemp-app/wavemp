namespace WaveMP.Core.Imports.Pipelines;

/// <summary>
/// The one way into the library for new files: checks a complete file (readable, supported, not protected), reads
/// its tags, places it with the layout template of the organizer in a writable media source, looks for a song that is
/// already there, moves it into the library, adds it (its song starts unreviewed, so it is listed in the review) and
/// looks up its metadata in the online services. Each step is written before it happens; an import interrupted by a
/// restart goes on where it stopped.
/// </summary>
public interface IImportPipeline
{
    /// <summary>
    /// Takes an import that waits or was interrupted through the pipeline. Nothing happens for other imports.
    /// </summary>
    /// <exception cref="WaveMP.Core.Metadata.Probes.ProbeUnavailableException">ffprobe cannot be started; the import
    /// waits again.</exception>
    Task ProcessAsync(Guid id, CancellationToken cancellationToken = default);
}
