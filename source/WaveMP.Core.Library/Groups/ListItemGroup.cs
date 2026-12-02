using WaveMP.Data.Projections;

namespace WaveMP.Core.Library.Groups;

/// <summary>
/// The group of an entry of a list as the clients show it: its key, its kind and what it names.
/// </summary>
/// <param name="Key">Equal for the entries of one group and different for every other group of the list (see
/// <see cref="ListGroupKey.Key"/>).</param>
/// <param name="Kind">What the entries of the group have in common.</param>
/// <param name="Letter">The sort group of the text the list is sorted by (see <see cref="Data.Texts.SortGroups"/>);
/// <c>null</c> if the list is not sorted by a text.</param>
/// <param name="Album">The album of a group of <see cref="ListGroupKind.Album"/>.</param>
/// <param name="Artist">The artist of a group of <see cref="ListGroupKind.Artist"/>.</param>
/// <param name="Genre">The genre of a group of <see cref="ListGroupKind.Genre"/>.</param>
/// <param name="Year">The year of a group of <see cref="ListGroupKind.Year"/>.</param>
public sealed record ListItemGroup(
    string Key,
    ListGroupKind Kind,
    string? Letter = null,
    GroupAlbumRow? Album = null,
    GroupArtistRow? Artist = null,
    GroupGenreRow? Genre = null,
    int? Year = null);
