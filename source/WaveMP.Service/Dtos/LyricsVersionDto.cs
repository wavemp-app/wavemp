namespace WaveMP.Service.Dtos;

/// <summary>
/// Earlier lyrics of a song that an admin replaced: a lyrics file of the media folder or lyrics stored in the database.
/// WaveMP kept a copy in its data folder, checked byte by byte, before they were replaced.
/// </summary>
public sealed class LyricsVersionDto
{
    /// <summary>
    /// Id of the earlier lyrics; RestoreTrackLyricsVersion puts them back.
    /// </summary>
    public required Guid Id { get; init; }

    /// <summary>
    /// The name the file had in the media folder, e.g. <c>Song.lrc</c>; for lyrics of the database the name the lyrics
    /// file of the song would have.
    /// </summary>
    public required string FileName { get; init; }

    /// <summary>
    /// Where the lyrics were kept before they were replaced.
    /// </summary>
    public required LyricsVersionOriginDto Origin { get; init; }

    /// <summary>
    /// When the lyrics were replaced.
    /// </summary>
    public required DateTimeOffset ReplacedAt { get; init; }

    /// <summary>
    /// Size of the lyrics in bytes (UTF-8 for lyrics of the database).
    /// </summary>
    public required long Size { get; init; }

    /// <summary>
    /// Whether the lyrics of the song (its lyrics file, otherwise its lyrics in the database) have the same content
    /// right now, e.g. after these were restored.
    /// </summary>
    public required bool IsCurrent { get; init; }

    /// <summary>
    /// How its lyrics follow the music.
    /// </summary>
    public required LyricsTypeDto Type { get; init; }

    /// <summary>
    /// Number of its lines with text; 0 if the copy is damaged.
    /// </summary>
    public required int LineCount { get; init; }

    /// <summary>
    /// Its first lines with text (at most 3), without times, as they are in the lyrics.
    /// </summary>
    public required IReadOnlyList<string> Preview { get; init; }
}
