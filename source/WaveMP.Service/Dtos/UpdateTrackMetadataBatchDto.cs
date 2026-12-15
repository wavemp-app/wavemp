using System.ComponentModel.DataAnnotations;
using WaveMP.Core.Scanning.Edits;

namespace WaveMP.Service.Dtos;

/// <summary>
/// Changes several tracks at once: the same fields in every track, optionally the tracks numbered in the order of the
/// selection and the same own cover for every track.
/// </summary>
public sealed class UpdateTrackMetadataBatchDto
{
    /// <summary>
    /// The tracks in the order of the selection; unknown ids are reported as NotFound, duplicates count once.
    /// </summary>
    [Required]
    [Length(1, TrackMetadataBatchRequest.MaxTracks)]
    public required IReadOnlyList<Guid> TrackIds { get; init; }

    /// <summary>
    /// The fields that change in every track; missing fields stay as they are.
    /// </summary>
    public TrackMetadataBatchChangesDto? Changes { get; init; }

    /// <summary>
    /// Numbers the tracks in the order of the selection, from 1.
    /// </summary>
    public bool NumberInSelectionOrder { get; init; }

    /// <summary>
    /// A JPEG, PNG or WebP picture (base64, 10 MiB at most by default) that becomes the own cover of every track, as
    /// SetTrackCover sets it; missing keeps the covers.
    /// </summary>
    public byte[]? Cover { get; init; }
}
