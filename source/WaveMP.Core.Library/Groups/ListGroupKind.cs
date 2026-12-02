namespace WaveMP.Core.Library.Groups;

/// <summary>
/// What the entries of a group of a list have in common.
/// </summary>
public enum ListGroupKind
{
    /// <summary>
    /// The album: tracks of one album.
    /// </summary>
    Album,

    /// <summary>
    /// The artist: tracks of one artist, or albums of one album artist.
    /// </summary>
    Artist,

    /// <summary>
    /// The sort group of the text the list is sorted by (see <see cref="Data.Texts.SortGroups"/>).
    /// </summary>
    Letter,

    /// <summary>
    /// The year: tracks or albums of one year.
    /// </summary>
    Year,

    /// <summary>
    /// The value is unknown: tracks without album and artist, without artist, without genre or without year, albums
    /// without album artist or without year.
    /// </summary>
    Unknown,

    /// <summary>
    /// The genre: tracks of one genre.
    /// </summary>
    Genre,
}
