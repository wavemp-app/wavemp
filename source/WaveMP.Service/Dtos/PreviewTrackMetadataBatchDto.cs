using System.ComponentModel.DataAnnotations;
using WaveMP.Core.Scanning.Edits;

namespace WaveMP.Service.Dtos;

/// <summary>
/// A selection of tracks and the changes the metadata editor of several tracks would write, without the picture of
/// the cover.
/// </summary>
public sealed class PreviewTrackMetadataBatchDto
{
    /// <summary>
    /// The tracks in the order of the selection; unknown ids are counted as missing, duplicates count once.
    /// </summary>
    [Required]
    [Length(1, TrackMetadataBatchRequest.MaxTracks)]
    public required IReadOnlyList<Guid> TrackIds { get; init; }

    /// <summary>
    /// The fields that change; without it nothing changes and only the values of the tracks are given.
    /// </summary>
    public TrackMetadataBatchChangesDto? Changes { get; init; }

    /// <summary>
    /// Numbers the tracks in the order of the selection, from 1.
    /// </summary>
    public bool NumberInSelectionOrder { get; init; }

    /// <summary>
    /// Whether every track gets the same new cover.
    /// </summary>
    public bool SetCover { get; init; }
}
