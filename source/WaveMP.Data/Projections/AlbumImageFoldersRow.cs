namespace WaveMP.Data.Projections;

/// <summary>
/// An album with the folders of its tracks, to find the place of its cover in the media folder.
/// </summary>
/// <param name="AlbumId">Id of the album.</param>
/// <param name="Title">Title of the album.</param>
/// <param name="Folders">The folders of its tracks.</param>
public sealed record AlbumImageFoldersRow(Guid AlbumId, string Title, IReadOnlyList<LibraryImageFolderRow> Folders);
