using WaveMP.Core.Images.Covers;

namespace WaveMP.Core.Images.Versions;

/// <summary>
/// Whose picture it is: the cover of an album or a song, or the picture of an artist.
/// </summary>
public enum PictureOwnerKind
{
    Album,
    Track,
    Artist,
}

/// <summary>
/// The album, song or artist a picture of the media folder belongs to.
/// </summary>
public sealed record PictureOwner(PictureOwnerKind Kind, Guid Id)
{
    public static PictureOwner Album(Guid albumId)
    {
        return new PictureOwner(PictureOwnerKind.Album, albumId);
    }

    public static PictureOwner Track(Guid trackId)
    {
        return new PictureOwner(PictureOwnerKind.Track, trackId);
    }

    public static PictureOwner Artist(Guid artistId)
    {
        return new PictureOwner(PictureOwnerKind.Artist, artistId);
    }

    /// <summary>
    /// The owner of a cover of an album or a song.
    /// </summary>
    public static PictureOwner Of(LibraryCoverOwner owner)
    {
        return owner.AlbumId is { } albumId ? Album(albumId) : Track(owner.TrackId!.Value);
    }
}
