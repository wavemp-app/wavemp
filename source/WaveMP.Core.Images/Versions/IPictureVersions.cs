namespace WaveMP.Core.Images.Versions;

/// <summary>
/// The earlier pictures of albums, songs and artists that admins replaced in the media folder (see
/// <see cref="Files.IReplacedPictureArchive"/>). The pictures of an owner are those that were in the place of its
/// picture: in the folder where its picture goes and with one of the names of that picture (e.g. <c>cover</c> and
/// <c>Title.album</c> in the folder of an album, the name of the song next to it, <c>artist</c> in the folder of an
/// artist), with any picture extension. A restore goes through the cover or artist picture services, so it is an
/// explicit replacement like any other.
/// </summary>
public interface IPictureVersions
{
    /// <summary>
    /// The earlier pictures of the owner whose copies are still there, the latest first; empty if the owner has no
    /// place in the media folder, <c>null</c> if it does not exist.
    /// </summary>
    Task<IReadOnlyList<PictureVersion>?> ListAsync(PictureOwner owner, CancellationToken cancellationToken = default);

    /// <summary>
    /// The content of an earlier picture for its preview; <c>null</c> if it is unknown, gone or damaged.
    /// </summary>
    Task<PictureVersionContent?> ReadAsync(Guid versionId, CancellationToken cancellationToken = default);

    /// <summary>
    /// The content of an earlier picture of the owner, checked against its SHA-256, to restore it.
    /// </summary>
    Task<PictureVersionRead> ReadOfAsync(
        PictureOwner owner,
        Guid versionId,
        CancellationToken cancellationToken = default);
}
