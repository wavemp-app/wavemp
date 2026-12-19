using System.ComponentModel.DataAnnotations;

namespace WaveMP.Service.Dtos;

/// <summary>
/// Files of a track to delete (or to preview the deletion of).
/// </summary>
public sealed class TrackFileDeletionDto
{
    /// <summary>
    /// The most files one request deletes; a song rarely has more than a few.
    /// </summary>
    public const int MaxFiles = 100;

    /// <summary>
    /// The files, by the ids ListTrackFiles gives them; duplicates count once. At most 100.
    /// </summary>
    [Required]
    [Length(1, MaxFiles)]
    public required IReadOnlyList<Guid> FileIds { get; init; }
}
