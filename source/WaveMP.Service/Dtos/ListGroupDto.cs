namespace WaveMP.Service.Dtos;

/// <summary>
/// A group of a list: the run of consecutive entries of one group (see ListItemGroup), in the order of the list. Every
/// group appears once. Contains no display texts; clients name the group from its kind and data.
/// </summary>
public sealed class ListGroupDto
{
    /// <summary>
    /// The key of the group, the same as the key of the group of each of its entries in the list.
    /// </summary>
    public required string Key { get; init; }

    public required ListGroupKindDto Kind { get; init; }

    /// <summary>
    /// Index of the first entry of the group in the list, starting at 0: the offset of the list at which the group
    /// starts.
    /// </summary>
    public required int Position { get; init; }

    /// <summary>
    /// Number of entries of the group.
    /// </summary>
    public required int Count { get; init; }

    /// <summary>
    /// The album of a group of the kind Album; null otherwise.
    /// </summary>
    public AlbumReferenceDto? Album { get; init; }

    /// <summary>
    /// The artist of a group of the kind Artist; null otherwise.
    /// </summary>
    public ArtistReferenceDto? Artist { get; init; }

    /// <summary>
    /// The genre of a group of the kind Genre; null otherwise.
    /// </summary>
    public GenreReferenceDto? Genre { get; init; }

    /// <summary>
    /// The letter of the text the list is sorted by, the same for all entries of the group (see the letter of
    /// ListItemGroup); the quick jump offers these letters in the order of the groups. Null if the list is not sorted
    /// by a text.
    /// </summary>
    public string? Letter { get; init; }

    /// <summary>
    /// The year of a group of the kind Year; null otherwise.
    /// </summary>
    public int? Year { get; init; }

    /// <summary>
    /// Whether the album of the group has a cover (GetAlbumCover); false for groups without album.
    /// </summary>
    public required bool HasCover { get; init; }
}
