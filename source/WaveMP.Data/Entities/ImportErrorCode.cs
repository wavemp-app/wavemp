namespace WaveMP.Data.Entities;

/// <summary>
/// Why a file of the import pipeline was rejected or failed. Stored as its name.
/// </summary>
public enum ImportErrorCode
{
    /// <summary>
    /// The library does not use files with this extension, or the file holds neither audio nor video.
    /// </summary>
    UnsupportedFormat,

    /// <summary>
    /// The file cannot be read: it is damaged or no media file.
    /// </summary>
    Unreadable,

    /// <summary>
    /// The file is protected by a copy protection (DRM) and cannot be played.
    /// </summary>
    Protected,

    /// <summary>
    /// A file of the same name is already at the place of the layout template.
    /// </summary>
    AlreadyExists,

    /// <summary>
    /// The file is larger than an import takes.
    /// </summary>
    TooLarge,

    /// <summary>
    /// The file is not complete: fewer bytes than announced arrived.
    /// </summary>
    Incomplete,

    /// <summary>
    /// The upload stopped and did not go on in time.
    /// </summary>
    UploadExpired,

    /// <summary>
    /// There is no active media source, or the chosen one is gone or its folder is missing.
    /// </summary>
    NoMediaSource,

    /// <summary>
    /// The folder of the media source cannot be written (e.g. mounted read-only).
    /// </summary>
    MediaSourceNotWritable,

    /// <summary>
    /// The layout template gives no usable place for the file.
    /// </summary>
    InvalidTarget,

    /// <summary>
    /// The file vanished from the staging folder or the import folder before it was in the library.
    /// </summary>
    FileMissing,

    /// <summary>
    /// A song of the library with the same artist and title and a similar duration already has a file of this kind;
    /// the import folder skips such files when its settings say so.
    /// </summary>
    Duplicate,

    /// <summary>
    /// An unexpected error; the log of the server has the details.
    /// </summary>
    Unexpected,
}
