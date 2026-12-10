using WaveMP.Core.Lyrics.Documents;
using WaveMP.Data.Entities;

namespace WaveMP.Core.Lyrics.Versions;

/// <summary>
/// Earlier lyrics of a song that an admin replaced, kept as a checked copy in the data folder.
/// </summary>
/// <param name="Id">Id of the copy.</param>
/// <param name="FileName">The name the file had in the media folder; for lyrics of the database the name the lyrics
/// file of the song would have.</param>
/// <param name="Origin">Where the lyrics were kept: in the lyrics file or in the database.</param>
/// <param name="ReplacedAt">When it was replaced.</param>
/// <param name="Size">Size in bytes.</param>
/// <param name="IsCurrent">Whether the lyrics of the song (its lyrics file, otherwise its lyrics in the database) have
/// the same content right now, e.g. after the copy was restored.</param>
/// <param name="Type">How its lyrics follow the music.</param>
/// <param name="LineCount">Number of its lines with text.</param>
/// <param name="Preview">Its first lines with text, without times.</param>
public sealed record LyricsVersion(
    Guid Id,
    string FileName,
    ReplacedLyricsOrigin Origin,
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
    /// The current lyrics (the lyrics file or the lyrics stored in the database) could not be copied into the data
    /// folder and checked first; nothing was changed.
    /// </summary>
    BackupFailed,
}
