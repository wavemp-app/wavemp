namespace WaveMP.Service.Dtos;

/// <summary>
/// How many tracks a changed field changes.
/// </summary>
public sealed class TrackMetadataFieldChangeDto
{
    public required TrackMetadataBatchFieldDto Field { get; init; }

    /// <summary>
    /// Number of tracks whose value changes; tracks that have the value already, or whose tags cannot be written, do
    /// not count. Every track that exists counts for the cover.
    /// </summary>
    public required int TrackCount { get; init; }
}
