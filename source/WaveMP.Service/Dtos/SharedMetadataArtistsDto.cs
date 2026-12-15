namespace WaveMP.Service.Dtos;

/// <summary>
/// The artists of several tracks.
/// </summary>
public sealed class SharedMetadataArtistsDto
{
    /// <summary>
    /// Whether all tracks have the same artists with the same roles in the same order.
    /// </summary>
    public required MetadataValueStateDto State { get; init; }

    /// <summary>
    /// The artists of all tracks in their order; empty if they differ or none has artists.
    /// </summary>
    public required IReadOnlyList<ArtistNameDto> Artists { get; init; }
}
