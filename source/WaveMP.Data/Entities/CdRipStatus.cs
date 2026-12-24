namespace WaveMP.Data.Entities;

/// <summary>
/// Where a ripped CD is on its way into the library. Stored as its name.
/// </summary>
public enum CdRipStatus
{
    /// <summary>
    /// The rip waits for the WAV files of its tracks.
    /// </summary>
    Uploading,

    /// <summary>
    /// All tracks are there; the rip waits for its turn.
    /// </summary>
    Queued,

    /// <summary>
    /// The disc is looked up and its tracks are encoded (see <see cref="CdRip.Stage"/>).
    /// </summary>
    Processing,

    /// <summary>
    /// The FLAC files are in the import pipeline; the rip waits for their imports to end.
    /// </summary>
    Importing,

    /// <summary>
    /// The imports of all tracks ended; each import tells its own result.
    /// </summary>
    Completed,

    /// <summary>
    /// The rip stopped (see <see cref="CdRip.ErrorCode"/>).
    /// </summary>
    Failed,
}
