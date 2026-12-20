namespace WaveMP.Core.Images.Covers;

/// <summary>
/// Sets the covers of albums and songs. A cover is written next to the media files (see
/// <see cref="Placements.LibraryImagePlaces"/>) and replaces the pictures there that would hide it, each kept as a
/// checked copy in the data folder first; the folder is read again at once. If the media folder cannot be written or
/// has no unambiguous place, the cover is kept in the data folder and shown first (see
/// <see cref="Data.Entities.OnlineCover"/>).
/// </summary>
public interface ILibraryCoverService
{
    /// <summary>
    /// Sets a picture an admin added (upload, drop, paste, address or the front cover of a release from the online
    /// search): it is decoded and written anew as JPEG without its metadata.
    /// </summary>
    /// <param name="owner">The album or song.</param>
    /// <param name="picture">The picture as it arrived.</param>
    /// <param name="releaseId">The release of MusicBrainz the picture belongs to, if any.</param>
    /// <param name="cancellationToken">Aborts the change.</param>
    Task<LibraryCoverSaveResult> UploadAsync(
        LibraryCoverOwner owner,
        ReadOnlyMemory<byte> picture,
        Guid? releaseId = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Decodes a picture an admin added and writes it anew as JPEG without its metadata, like
    /// <see cref="UploadAsync"/>, but sets it nowhere: a picture for several covers is decoded once and set with
    /// <see cref="SaveAsync"/> for each of them.
    /// </summary>
    /// <param name="picture">The picture as it arrived.</param>
    /// <param name="cancellationToken">Aborts the decoding.</param>
    Task<LibraryCoverPicture> PrepareAsync(ReadOnlyMemory<byte> picture, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sets a picture as it is, without decoding it; <see cref="UploadAsync"/> is the way for new pictures.
    /// </summary>
    /// <param name="owner">The album or song.</param>
    /// <param name="picture">The picture.</param>
    /// <param name="releaseId">The release of MusicBrainz the picture belongs to, if any.</param>
    /// <param name="cancellationToken">Aborts the change.</param>
    Task<LibraryCoverSaveResult> SaveAsync(
        LibraryCoverOwner owner,
        byte[] picture,
        Guid? releaseId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Sets a picture as it is for an album or song that has none yet, without an admin asking for it (e.g. the upgrade
    /// to the fixed names of the pictures): it is written next to the media files under the fixed name, but never
    /// replaces a file there (<see cref="LibraryCoverSaveStatus.NameTaken"/> if a file has the fixed name already).
    /// Where the media folder has no place or cannot be written, it is kept in the data folder.
    /// </summary>
    /// <param name="owner">The album or song.</param>
    /// <param name="picture">The picture.</param>
    /// <param name="cancellationToken">Aborts the change.</param>
    Task<LibraryCoverSaveResult> AddAsync(
        LibraryCoverOwner owner,
        byte[] picture,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Restores an earlier cover of the album or song (see <see cref="Versions.IPictureVersions"/>) unchanged, byte
    /// for byte, as its cover. Like every cover an admin sets, it replaces the pictures in its place, each kept as a
    /// checked copy first, so the current cover can be restored again.
    /// </summary>
    /// <param name="owner">The album or song.</param>
    /// <param name="versionId">The earlier cover.</param>
    /// <param name="cancellationToken">Aborts the change.</param>
    Task<LibraryCoverSaveResult> RestoreAsync(
        LibraryCoverOwner owner,
        Guid versionId,
        CancellationToken cancellationToken = default);
}
