namespace WaveMP.Data.Entities;

/// <summary>
/// Where a file of the import pipeline stands. Stored as its name.
/// </summary>
public enum ImportStatus
{
    /// <summary>
    /// The file is being uploaded; it is not complete yet.
    /// </summary>
    Uploading,

    /// <summary>
    /// The file is complete and waits for the pipeline.
    /// </summary>
    Queued,

    /// <summary>
    /// The pipeline works on the file (see <see cref="ImportItem.Stage"/>).
    /// </summary>
    Processing,

    /// <summary>
    /// The file is in the library (see <see cref="ImportItem.TrackId"/>).
    /// </summary>
    Imported,

    /// <summary>
    /// The file was not taken: it is not supported, broken, protected or already in the library (see
    /// <see cref="ImportItem.ErrorCode"/>). The file is deleted.
    /// </summary>
    Rejected,

    /// <summary>
    /// The file could not be imported for a reason outside of the file, e.g. no writable media source or an upload
    /// that stopped (see <see cref="ImportItem.ErrorCode"/>). The file is deleted.
    /// </summary>
    Failed,
}
