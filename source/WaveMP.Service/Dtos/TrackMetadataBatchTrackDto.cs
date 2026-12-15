namespace WaveMP.Service.Dtos;

/// <summary>
/// One track of a selection as the metadata editor of several tracks would change it.
/// </summary>
public sealed class TrackMetadataBatchTrackDto
{
    public required Guid TrackId { get; init; }

    /// <summary>
    /// Title of the track as the metadata editor shows it.
    /// </summary>
    public required string Title { get; init; }

    /// <summary>
    /// Whether the tags of the track can be written; only editable tracks get changed tags.
    /// </summary>
    public required TrackMetadataStatusDto Status { get; init; }

    /// <summary>
    /// Number of the track after the change: its number in the order of the selection when the tracks are numbered,
    /// otherwise its current number.
    /// </summary>
    public int? TrackNumber { get; init; }

    /// <summary>
    /// The fields that change in this track.
    /// </summary>
    public required IReadOnlyList<TrackMetadataBatchFieldDto> ChangedFields { get; init; }
}
