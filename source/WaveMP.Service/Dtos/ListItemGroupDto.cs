namespace WaveMP.Service.Dtos;

/// <summary>
/// The group of an entry of a sorted list. The server alone sorts and groups the lists, with one normalized key: the
/// entries of a group are always consecutive in the list, in both directions, so every group appears once. Clients show
/// a heading where the key changes and form no groups of their own. Contains no display texts; clients name the group
/// from its kind and data.
/// </summary>
public sealed class ListItemGroupDto
{
    /// <summary>
    /// Equal for the entries of one group and different for every other group of the list; the same key as the group
    /// of the group endpoint of the list (e.g. ListTrackGroups). For the kind Letter it is the letter itself.
    /// </summary>
    public required string Key { get; init; }

    public required ListGroupKindDto Kind { get; init; }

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
    /// The letter of the text the list is sorted by, the same for all entries of the group: the first letter or digit
    /// of the normalized text in upper case without accents (a symbol or emoji at the start does not count, so
    /// "Chillout" behind an emoji has "C", "2Pac" has "2", "Жанна" has "Ж"), or "#" for a text without any letter or
    /// digit and for entries without the text. "#" always comes last, in both directions. Null if the list is not
    /// sorted by a text.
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
