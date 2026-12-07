namespace WaveMP.Core.Lyrics.Files;

/// <summary>
/// The result of writing a lyrics file.
/// </summary>
public enum LyricsFileWriteStatus
{
    /// <summary>
    /// The file holds the content.
    /// </summary>
    Created,

    /// <summary>
    /// A file with the name already exists; it was not changed.
    /// </summary>
    Exists,

    /// <summary>
    /// The folder is not writable (read-only mount, missing permission) or gone.
    /// </summary>
    NotWritable,

    /// <summary>
    /// The file to replace could not be copied into the data folder and checked, or it changed while it was copied; it
    /// was not changed.
    /// </summary>
    BackupFailed,
}
