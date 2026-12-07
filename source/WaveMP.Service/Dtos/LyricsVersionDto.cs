namespace WaveMP.Service.Dtos;

/// <summary>
/// An earlier lyrics file of a song that an admin replaced in the media folder. WaveMP kept a copy in its data folder,
/// checked byte by byte, before the file was replaced.
/// </summary>
public sealed class LyricsVersionDto
{
    /// <summary>
    /// Id of the earlier lyrics file; RestoreTrackLyricsVersion puts it back.
    /// </summary>
    public required Guid Id { get; init; }

    /// <summary>
    /// The name the file had in the media folder, e.g. <c>Song.lrc</c>.
    /// </summary>
    public required string FileName { get; init; }

    /// <summary>
    /// When the file was replaced.
    /// </summary>
    public required DateTimeOffset ReplacedAt { get; init; }

    /// <summary>
    /// Size of the file in bytes.
    /// </summary>
    public required long Size { get; init; }

    /// <summary>
    /// Whether the lyrics file of the song has the same content right now, e.g. after this one was restored.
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
    /// Its first lines with text (at most 3), without times, as they are in the file.
    /// </summary>
    public required IReadOnlyList<string> Preview { get; init; }
}
