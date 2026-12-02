namespace WaveMP.Core.Library.Groups;

/// <summary>
/// The group of an entry of a sorted list (see <see cref="ListGroupings"/>).
/// </summary>
/// <param name="Key">Equal for the entries of one group and different for every other group of the list: the sort group
/// itself for <see cref="ListGroupKind.Letter"/> (e.g. <c>C</c>), otherwise the kind and the id or year, e.g.
/// <c>album:&lt;id&gt;</c>, <c>artist:&lt;id&gt;</c>, <c>genre:&lt;id&gt;</c>, <c>year:1999</c> or
/// <c>unknown</c>.</param>
/// <param name="Kind">What the entries of the group have in common.</param>
/// <param name="Letter">The sort group of the text the list is sorted by (see <see cref="Data.Texts.SortGroups"/>),
/// the same for all entries of the group; <c>null</c> if the list is not sorted by a text.</param>
/// <param name="AlbumId">The album of a group of <see cref="ListGroupKind.Album"/>.</param>
/// <param name="ArtistId">The artist of a group of <see cref="ListGroupKind.Artist"/>.</param>
/// <param name="GenreId">The genre of a group of <see cref="ListGroupKind.Genre"/>.</param>
/// <param name="Year">The year of a group of <see cref="ListGroupKind.Year"/>.</param>
public sealed record ListGroupKey(
    string Key,
    ListGroupKind Kind,
    string? Letter = null,
    Guid? AlbumId = null,
    Guid? ArtistId = null,
    Guid? GenreId = null,
    int? Year = null);
