namespace WaveMP.Service.Dtos;

/// <summary>
/// The fields of a selection of tracks that the metadata editor of several tracks offers, each with the value all
/// tracks share or as different. Texts are compared as the library stores them (trimmed, white space joined),
/// artists by name and role in their order. The title is not part of it: it is never changed for several tracks.
/// </summary>
public sealed class TrackMetadataSelectionDto
{
    public required SharedMetadataArtistsDto Artists { get; init; }

    public required SharedMetadataTextDto Album { get; init; }

    public required SharedMetadataNamesDto AlbumArtists { get; init; }

    public required SharedMetadataNumberDto Year { get; init; }

    public required SharedMetadataNumberDto DiscNumber { get; init; }

    public required SharedMetadataTextDto Genre { get; init; }

    public required SharedMetadataTextDto Mood { get; init; }
}
