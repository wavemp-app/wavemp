using System.Globalization;
using WaveMP.Data.Projections;
using WaveMP.Data.Repositories;
using WaveMP.Data.Texts;

namespace WaveMP.Core.Library.Groups;

/// <summary>
/// The one rule that gives the entries of the sorted lists their groups, used for the group of every entry of a page
/// and for the group endpoints alike. It takes the sort group of the text the list is sorted by from the database
/// (see <see cref="SortGroups"/>), the same key the database sorts by, so a group never comes back later in the list,
/// in both directions:
/// <list type="bullet">
/// <item>Tracks by album artist or album: the album; tracks without album by their artist, tracks without both as
/// unknown. By artist: the artist. By genre: the genre. By year: the year. By title: the letter of the title. The
/// other keys (duration, first seen, rating, relevance) have no groups.</item>
/// <item>Albums by artist: the album artist. By title: the letter of the title. By year: the year. The other keys
/// have no groups.</item>
/// <item>Artists, genres and moods by name: the letter of the name. The other keys have no groups.</item>
/// </list>
/// A list without groups gives its entries none (<c>null</c>).
/// </summary>
public static class ListGroupings
{
    public const string UnknownKey = "unknown";

    public static bool IsGrouped(TrackSortField sort)
    {
        return sort is TrackSortField.AlbumArtist
            or TrackSortField.Album
            or TrackSortField.Artist
            or TrackSortField.Genre
            or TrackSortField.Year
            or TrackSortField.Title;
    }

    public static bool IsGrouped(AlbumSortField sort)
    {
        return sort is AlbumSortField.Artist or AlbumSortField.Title or AlbumSortField.Year;
    }

    public static bool IsGrouped(ArtistSortField sort)
    {
        return sort == ArtistSortField.Name;
    }

    public static bool IsGrouped(GenreSortField sort)
    {
        return sort == GenreSortField.Name;
    }

    public static bool IsGrouped(MoodSortField sort)
    {
        return sort == MoodSortField.Name;
    }

    public static ListGroupKey? Track(TrackSortField sort, GroupKeyRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return sort switch
        {
            TrackSortField.AlbumArtist or TrackSortField.Album => row.AlbumId is { } albumId
                ? Album(albumId, row.Letter)
                : row.ArtistId is { } artistId
                    ? Artist(artistId, row.Letter)
                    : Unknown(row.Letter),
            TrackSortField.Artist => row.ArtistId is { } artistId ? Artist(artistId, row.Letter) : Unknown(row.Letter),
            TrackSortField.Genre => row.GenreId is { } genreId
                ? new ListGroupKey($"genre:{genreId}", ListGroupKind.Genre, row.Letter, GenreId: genreId)
                : Unknown(row.Letter),
            TrackSortField.Year => Year(row.Year),
            TrackSortField.Title => Letter(row.Letter),
            _ => null,
        };
    }

    public static ListGroupKey? Album(AlbumSortField sort, GroupKeyRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return sort switch
        {
            AlbumSortField.Artist => row.ArtistId is { } artistId ? Artist(artistId, row.Letter) : Unknown(row.Letter),
            AlbumSortField.Title => Letter(row.Letter),
            AlbumSortField.Year => Year(row.Year),
            _ => null,
        };
    }

    public static ListGroupKey? Artist(ArtistSortField sort, GroupKeyRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return IsGrouped(sort) ? Letter(row.Letter) : null;
    }

    public static ListGroupKey? Genre(GenreSortField sort, GroupKeyRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return IsGrouped(sort) ? Letter(row.Letter) : null;
    }

    public static ListGroupKey? Mood(MoodSortField sort, GroupKeyRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return IsGrouped(sort) ? Letter(row.Letter) : null;
    }

    private static ListGroupKey Album(Guid albumId, string? letter)
    {
        return new ListGroupKey($"album:{albumId}", ListGroupKind.Album, letter, AlbumId: albumId);
    }

    private static ListGroupKey Artist(Guid artistId, string? letter)
    {
        return new ListGroupKey($"artist:{artistId}", ListGroupKind.Artist, letter, ArtistId: artistId);
    }

    private static ListGroupKey Year(int? year)
    {
        return year is { } value
            ? new ListGroupKey(
                $"year:{value.ToString(CultureInfo.InvariantCulture)}",
                ListGroupKind.Year,
                Year: value)
            : Unknown(null);
    }

    /// <summary>
    /// The group of the sort group itself; an entry without one is filed under <see cref="SortGroups.Other"/>.
    /// </summary>
    private static ListGroupKey Letter(string? letter)
    {
        string group = letter ?? SortGroups.Other;
        return new ListGroupKey(group, ListGroupKind.Letter, group);
    }

    private static ListGroupKey Unknown(string? letter)
    {
        return new ListGroupKey(UnknownKey, ListGroupKind.Unknown, letter);
    }
}
