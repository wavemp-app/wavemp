using System.ComponentModel.DataAnnotations;

namespace WaveMP.Service.Dtos;

/// <summary>
/// A song of an imported playlist, as the file or the source names it.
/// </summary>
public sealed class ImportSongDto
{
    /// <summary>
    /// The title.
    /// </summary>
    [Required]
    [StringLength(512)]
    public required string Title { get; init; }

    /// <summary>
    /// The artists, one by one or as one text; empty or missing if unknown.
    /// </summary>
    [MaxLength(50)]
    public IReadOnlyList<string>? Artists { get; init; }

    /// <summary>
    /// The album; null if unknown.
    /// </summary>
    [StringLength(512)]
    public string? Album { get; init; }

    /// <summary>
    /// The duration in milliseconds; null if unknown.
    /// </summary>
    [Range(0, long.MaxValue)]
    public long? DurationMilliseconds { get; init; }

    /// <summary>
    /// Path or address of the file the playlist names; a song of the library whose file has the same folder and name
    /// is found by it. Null without one.
    /// </summary>
    [StringLength(4096)]
    public string? Path { get; init; }

    /// <summary>
    /// The International Standard Recording Code, if the source names one; an invalid code is ignored. Songs of the
    /// library are found by their tags as without it.
    /// </summary>
    [StringLength(32)]
    public string? Isrc { get; init; }
}
