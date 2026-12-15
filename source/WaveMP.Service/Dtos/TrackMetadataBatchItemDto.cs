namespace WaveMP.Service.Dtos;

/// <summary>
/// One track of a change of several tracks.
/// </summary>
public sealed class TrackMetadataBatchItemDto
{
    public required Guid TrackId { get; init; }

    /// <summary>
    /// What happened to the tags of the track.
    /// </summary>
    public required TrackMetadataBatchOutcomeDto Outcome { get; init; }

    /// <summary>
    /// The fields written into its file; empty unless the tags were written.
    /// </summary>
    public required IReadOnlyList<TrackMetadataBatchFieldDto> ChangedFields { get; init; }

    /// <summary>
    /// What happened to the cover of the track.
    /// </summary>
    public required TrackCoverOutcomeDto Cover { get; init; }
}
