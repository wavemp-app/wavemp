namespace WaveMP.Core.Scanning.Groupings;

/// <summary>
/// The fixed names of the pictures of albums and artists; they are no settings. An album has exactly one picture file:
/// <c>cover</c> (e.g. <c>cover.jpg</c>) in the folder of its songs, or the name after the album
/// (<c>Title.album.jpg</c>, see <see cref="Data.Repositories.AlbumCoverImage.AlbumNameSuffix"/>), which WaveMP writes
/// in a folder shared with other albums and which comes first. An artist has exactly one picture file:
/// <c>artist</c> (e.g. <c>artist.jpg</c>) in the folder of the artist. The picture of a song has the base name of the
/// song (<c>Song.jpg</c>). Pictures with other names (e.g. <c>folder.jpg</c> or <c>front.jpg</c>) are no pictures of
/// the library.
/// </summary>
public static class PictureNames
{
    /// <summary>
    /// The base name of the picture of an album in its folder.
    /// </summary>
    public const string AlbumCover = "cover";

    /// <summary>
    /// The base name of the picture of an artist in its folder.
    /// </summary>
    public const string ArtistPicture = "artist";

    /// <summary>
    /// <see cref="AlbumCover"/> as the list of names the scan looks for.
    /// </summary>
    public static IReadOnlyList<string> AlbumCovers { get; } = [AlbumCover];

    /// <summary>
    /// <see cref="ArtistPicture"/> as the list of names the scan looks for.
    /// </summary>
    public static IReadOnlyList<string> ArtistPictures { get; } = [ArtistPicture];
}
