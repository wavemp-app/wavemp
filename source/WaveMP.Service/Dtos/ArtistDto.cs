namespace WaveMP.Service.Dtos;

/// <summary>
/// An artist of the library.
/// </summary>
public sealed class ArtistDto
{
    public required Guid Id { get; init; }

    /// <summary>
    /// Name as first found in the media files.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Albums with the artist as album artist or with tracks of the artist.
    /// </summary>
    public required int AlbumCount { get; init; }

    /// <summary>
    /// Tracks of the artist or on albums of the artist.
    /// </summary>
    public required int TrackCount { get; init; }

    /// <summary>
    /// When the artist was found for the first time.
    /// </summary>
    public required DateTimeOffset FirstSeenAt { get; init; }

    /// <summary>
    /// Whether the current profile marked the artist as favorite.
    /// </summary>
    public required bool IsFavorite { get; init; }

    /// <summary>
    /// The picture of the artist: its own picture (GetArtistPicture) or a collage of its album covers.
    /// </summary>
    public required ArtistPictureDto Picture { get; init; }

    /// <summary>
    /// The group of the entry in the artist list (ListArtists) (see ListItemGroup), set by the list in the sort orders
    /// that group it; null elsewhere and in the sort orders without groups.
    /// </summary>
    public ListItemGroupDto? Group { get; init; }
}
