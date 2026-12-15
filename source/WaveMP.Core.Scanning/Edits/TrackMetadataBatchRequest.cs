using WaveMP.Core.Metadata.Tags;

namespace WaveMP.Core.Scanning.Edits;

/// <summary>
/// Changes of the metadata of several tracks at once.
/// </summary>
/// <param name="TrackIds">The tracks in the order of the selection; duplicates count once, at their first place.
/// </param>
/// <param name="Changes">The fields that change in every track; fields without a change stay as they are in each
/// track. The title and the number of a track are never changed for several tracks.</param>
/// <param name="NumberInSelectionOrder">Numbers the tracks in the order of the selection, from 1.</param>
/// <param name="SetCover">Whether every track gets the same own cover.</param>
public sealed record TrackMetadataBatchRequest(
    IReadOnlyList<Guid> TrackIds,
    TagChanges Changes,
    bool NumberInSelectionOrder = false,
    bool SetCover = false)
{
    /// <summary>
    /// Most tracks of one request.
    /// </summary>
    public const int MaxTracks = 500;

    /// <summary>
    /// The tracks without duplicates, in their order.
    /// </summary>
    public IReadOnlyList<Guid> DistinctTrackIds => [.. TrackIds.Distinct()];
}
