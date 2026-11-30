namespace WaveMP.Data.Repositories;

/// <summary>
/// A folder of a source with tracks of an album.
/// </summary>
/// <param name="AlbumId">Id of the album.</param>
/// <param name="SourceId">Id of the media source of the folder.</param>
/// <param name="DirectoryPath">Path of the folder relative to the folder of the source.</param>
/// <param name="AlbumTitle">Title of the album, to find a picture named after it (<c>Title.album.jpg</c>); <c>null</c>
/// leaves such pictures out.</param>
public sealed record AlbumFolder(Guid AlbumId, Guid SourceId, string DirectoryPath, string? AlbumTitle = null);
