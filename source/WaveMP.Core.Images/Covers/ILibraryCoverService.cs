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
    /// Sets a picture an admin added (upload, drop, paste or address): it is decoded and written anew as JPEG without
    /// its metadata.
    /// </summary>
    Task<LibraryCoverSaveResult> UploadAsync(
        LibraryCoverOwner owner,
        ReadOnlyMemory<byte> picture,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Sets a picture as it is, e.g. the front cover of a release from the online search.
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
}
