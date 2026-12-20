using WaveMP.Data.Projections;

namespace WaveMP.Data.Repositories;

/// <summary>
/// Data access of the pictures of the library that WaveMP writes next to the media files (covers of albums and tracks,
/// pictures of artists): where they go and which covers are still kept in the data folder. Nothing is tracked.
/// </summary>
public interface ILibraryImageRepository
{
    /// <summary>
    /// The album with the folders of its tracks, or <c>null</c> if it does not exist.
    /// </summary>
    Task<AlbumImageFoldersRow?> GetAlbumFoldersAsync(Guid albumId, CancellationToken cancellationToken = default);

    /// <summary>
    /// The albums with tracks in the folder <paramref name="directoryPath"/> of the source or in a folder below it, one
    /// entry per album and folder, with the title of the album.
    /// </summary>
    Task<IReadOnlyList<AlbumFolder>> ListAlbumFoldersAtAsync(
        Guid sourceId,
        string directoryPath,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The folders with tracks of an artist (as track artist or as album artist of their album), with its name; empty
    /// if the artist has none or does not exist.
    /// </summary>
    Task<IReadOnlyList<ArtistFolder>> GetArtistFoldersAsync(
        Guid artistId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The covers kept in the data folder, the oldest first.
    /// </summary>
    Task<IReadOnlyList<StoredCoverRow>> ListStoredCoversAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes the cover kept in the data folder with the id, but only while it still has the file name, so a cover
    /// stored in the meantime stays. Returns whether it was removed.
    /// </summary>
    Task<bool> RemoveStoredCoverAsync(Guid id, string fileName, CancellationToken cancellationToken = default);

    /// <summary>
    /// All picture files of the media folder that the scan found, ordered by source and path.
    /// </summary>
    Task<IReadOnlyList<PictureFileRow>> ListPictureFilesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// The links of picture files to albums and songs (covers from picture files, not embedded ones) and to artists
    /// (the picture file in the folder of the artist).
    /// </summary>
    Task<IReadOnlyList<PictureLinkRow>> ListPictureLinksAsync(CancellationToken cancellationToken = default);
}
