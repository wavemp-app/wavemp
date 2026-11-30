namespace WaveMP.Data.Repositories;

/// <summary>
/// A picture that may be the cover of the albums in its folder.
/// </summary>
public sealed record AlbumCoverImage(
    Guid MediaFileId,
    Guid SourceId,
    string RelativePath,
    string DirectoryPath,
    string NormalizedBaseName,
    string Extension,
    long Size,
    int? Width,
    int? Height)
{
    /// <summary>
    /// The end of the normalized base name of a picture that is the cover of the album named before it, e.g.
    /// <c>Reise, Reise.album.jpg</c> for the album "Reise, Reise". It belongs to that album only, also in a folder with
    /// several albums, and never to a song of the same name.
    /// </summary>
    public const string AlbumNameSuffix = ".ALBUM";
}
