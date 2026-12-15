namespace WaveMP.Service.Dtos;

/// <summary>
/// The album artists of several tracks.
/// </summary>
public sealed class SharedMetadataNamesDto
{
    /// <summary>
    /// Whether all tracks have the same album artists in the same order.
    /// </summary>
    public required MetadataValueStateDto State { get; init; }

    /// <summary>
    /// The album artists of all tracks in their order; empty if they differ or none has album artists.
    /// </summary>
    public required IReadOnlyList<string> Names { get; init; }
}
