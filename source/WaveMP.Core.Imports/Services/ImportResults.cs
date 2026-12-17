using WaveMP.Data.Entities;

namespace WaveMP.Core.Imports.Services;

/// <summary>
/// The outcome of the start of an upload in parts.
/// </summary>
public enum ImportStartStatus
{
    /// <summary>
    /// The import exists and waits for the parts of the file.
    /// </summary>
    Started,

    /// <summary>
    /// The name is empty or no name of a file.
    /// </summary>
    InvalidFileName,

    /// <summary>
    /// The library does not use files with this extension, or they are neither audio nor video.
    /// </summary>
    UnsupportedFormat,

    /// <summary>
    /// The file is larger than an import takes.
    /// </summary>
    TooLarge,
}

/// <summary>
/// The outcome of a part of an upload.
/// </summary>
public enum ImportAppendStatus
{
    /// <summary>
    /// The part is written; the import waits for the pipeline when the file is complete.
    /// </summary>
    Appended,

    /// <summary>
    /// There is no import with this id that the profile may see.
    /// </summary>
    NotFound,

    /// <summary>
    /// The import takes no more parts: the file is complete, or the import ended.
    /// </summary>
    NotUploading,

    /// <summary>
    /// The part does not start where the received bytes end; the import tells how many bytes it has.
    /// </summary>
    OffsetMismatch,

    /// <summary>
    /// The part goes beyond the announced size of the file.
    /// </summary>
    TooLarge,
}

/// <summary>
/// The outcome of the removal of an import.
/// </summary>
public enum ImportRemoveStatus
{
    /// <summary>
    /// The import is gone; an unfinished upload with its received bytes.
    /// </summary>
    Removed,

    /// <summary>
    /// There is no import with this id that the profile may see.
    /// </summary>
    NotFound,

    /// <summary>
    /// The pipeline works on the file; it can be removed once it ended.
    /// </summary>
    InProgress,
}

/// <summary>
/// The outcome of the start of an upload in parts, with the new import.
/// </summary>
public sealed record ImportStartResult(ImportStartStatus Status, ImportItem? Item = null);

/// <summary>
/// The outcome of a part of an upload, with the import after it (also for an offset that does not match).
/// </summary>
public sealed record ImportAppendResult(ImportAppendStatus Status, ImportItem? Item = null);
