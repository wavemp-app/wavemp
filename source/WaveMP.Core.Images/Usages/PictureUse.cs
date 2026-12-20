namespace WaveMP.Core.Images.Usages;

/// <summary>
/// What a picture file of the media folder is.
/// </summary>
public enum PictureUse
{
    /// <summary>
    /// The one picture of an album (<c>cover.jpg</c>, or <c>Title.album.jpg</c> in a folder shared with other albums).
    /// </summary>
    Album,

    /// <summary>
    /// The one picture of a song, with its base name (<c>Song.jpg</c>).
    /// </summary>
    Song,

    /// <summary>
    /// The one picture of an artist in its folder (<c>artist.jpg</c>).
    /// </summary>
    Artist,
}
