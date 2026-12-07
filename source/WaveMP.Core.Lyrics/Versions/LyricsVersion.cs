using WaveMP.Core.Lyrics.Documents;

namespace WaveMP.Core.Lyrics.Versions;

/// <summary>
/// An earlier lyrics file of a song that an admin replaced, kept as a checked copy in the data folder.
/// </summary>
/// <param name="Id">Id of the copy.</param>
/// <param name="FileName">The name the file had in the media folder.</param>
/// <param name="ReplacedAt">When it was replaced.</param>
/// <param name="Size">Size in bytes.</param>
/// <param name="IsCurrent">Whether the lyrics file of the song has the same content right now, e.g. after the copy was
/// restored.</param>
/// <param name="Type">How its lyrics follow the music.</param>
/// <param name="LineCount">Number of its lines with text.</param>
/// <param name="Preview">Its first lines with text, without times.</param>
public sealed record LyricsVersion(
    Guid Id,
    string FileName,
    DateTimeOffset ReplacedAt,
    long Size,
    bool IsCurrent,
    LyricsType Type,
    int LineCount,
    IReadOnlyList<string> Preview);

/// <summary>
/// What restoring an earlier lyrics file did.
/// </summary>
public enum LyricsVersionRestoreStatus
{
    /// <summary>
    /// The song has the lyrics of the earlier file again.
    /// </summary>
    Restored,

    /// <summary>
    /// The song does not exist.
    /// </summary>
    TrackNotFound,

    /// <summary>
    /// There is no such earlier lyrics file of the song, or its copy is gone.
    /// </summary>
    VersionNotFound,

    /// <summary>
    /// The copy differs from the file that was replaced (its size or SHA-256); it is not restored.
    /// </summary>
    VersionDamaged,

    /// <summary>
    /// The lyrics file of the song cannot be replaced (read-only folder or file).
    /// </summary>
    FileNotWritable,

    /// <summary>
    /// The current lyrics file could not be copied into the data folder and checked first; nothing was changed.
    /// </summary>
    BackupFailed,
}
