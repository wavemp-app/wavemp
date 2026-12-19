using System.ComponentModel.DataAnnotations;

namespace WaveMP.Service.Dtos;

/// <summary>
/// A split of a song (or a preview of it): the files that become a new song and its base name.
/// </summary>
public sealed class SplitTrackDto
{
    /// <summary>
    /// The most files one split takes; a song rarely has more than a few.
    /// </summary>
    public const int MaxFiles = 100;

    /// <summary>
    /// The longest base name in characters (a file name has at most 255 bytes).
    /// </summary>
    public const int MaxBaseNameLength = 255;

    /// <summary>
    /// The files that become the new song, by the ids ListTrackFiles gives them; duplicates count once. Each of the
    /// two songs needs an audio file or a video. Empty for a preview that only shows the files and the proposed base
    /// name. At most 100.
    /// </summary>
    [Required]
    [Length(0, MaxFiles)]
    public required IReadOnlyList<Guid> FileIds { get; init; }

    /// <summary>
    /// The base name of the new song (file name without extension) in the folder of the song; omitted or empty for
    /// the one WaveMP proposes, e.g. the base name of the song with " (Video)".
    /// </summary>
    [StringLength(MaxBaseNameLength)]
    public string? BaseName { get; init; }
}
