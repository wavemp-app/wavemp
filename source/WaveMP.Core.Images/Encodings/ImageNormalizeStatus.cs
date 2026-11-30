namespace WaveMP.Core.Images.Encodings;

/// <summary>
/// Outcome of writing a picture anew.
/// </summary>
public enum ImageNormalizeStatus
{
    /// <summary>
    /// The picture was decoded and written as a new file.
    /// </summary>
    Normalized,

    /// <summary>
    /// The content is no JPEG, PNG or WebP picture.
    /// </summary>
    UnsupportedFormat,

    /// <summary>
    /// The picture cannot be decoded, e.g. because it is damaged.
    /// </summary>
    Unreadable,

    /// <summary>
    /// Pictures cannot be processed: ffmpeg is missing or the data folder cannot be written.
    /// </summary>
    Unavailable,
}
