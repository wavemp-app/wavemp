using System.ComponentModel.DataAnnotations;

namespace WaveMP.Service.Dtos;

/// <summary>
/// Songs to merge into one (or to preview the merge of).
/// </summary>
public sealed class MergeTracksDto
{
    /// <summary>
    /// The most songs one merge takes.
    /// </summary>
    public const int MaxTracks = 10;

    /// <summary>
    /// The songs, at least 2 and at most 10 different ones; duplicates count once.
    /// </summary>
    [Required]
    [Length(2, MaxTracks)]
    public required IReadOnlyList<Guid> TrackIds { get; init; }

    /// <summary>
    /// The audio file the merged song keeps, by the id ListTrackFiles gives it; omitted for the one WaveMP proposes
    /// (the best one).
    /// </summary>
    public Guid? AudioFileId { get; init; }

    /// <summary>
    /// The video the merged song keeps; omitted for the one WaveMP proposes (the best one).
    /// </summary>
    public Guid? VideoFileId { get; init; }
}
