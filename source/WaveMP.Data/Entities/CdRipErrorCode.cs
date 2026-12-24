namespace WaveMP.Data.Entities;

/// <summary>
/// Why a ripped CD failed. Stored as its name.
/// </summary>
public enum CdRipErrorCode
{
    /// <summary>
    /// Not all WAV files arrived before the upload timed out.
    /// </summary>
    UploadExpired,

    /// <summary>
    /// The WAV file of a track is gone, e.g. the data folder was cleared.
    /// </summary>
    TrackMissing,

    /// <summary>
    /// ffmpeg could not encode a track to FLAC.
    /// </summary>
    EncodingFailed,

    /// <summary>
    /// Anything else; the log of the server tells more.
    /// </summary>
    Unexpected,
}
