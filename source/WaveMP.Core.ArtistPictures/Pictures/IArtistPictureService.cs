using WaveMP.Core.Caching.Covers;
using WaveMP.Data.Entities;

namespace WaveMP.Core.ArtistPictures.Pictures;

/// <summary>
/// The pictures of the artists. An artist shows the picture file in its folder (found by the scan), otherwise the
/// picture an admin uploaded, otherwise the picture an admin took over from the online lookup; without any of them the
/// clients show their placeholder (see <see cref="ArtistPictureView"/>). An artist never shows the covers of its
/// albums.
/// </summary>
public interface IArtistPictureService
{
    /// <summary>
    /// The shown picture of the artist as WebP: the picture file in its folder scaled to the size (rounded up to
    /// 96, 192, 300, 600, 1000 or 2000 pixels, keeping its shape; if it cannot be read, the next source), otherwise the
    /// uploaded, otherwise the online picture as square of 96, 300 or 1000 pixels (the size rounded up). Without a
    /// size, 1000 pixels. <see cref="CoverDeliveryResult.OwnerNotFound"/> for an unknown artist,
    /// <see cref="CoverDeliveryResult.NotFound"/> if it has no picture.
    /// </summary>
    Task<CoverDeliveryResult> GetShownAsync(Guid artistId, int? size, CancellationToken cancellationToken = default);

    /// <summary>
    /// The stored picture of the kind as square WebP of 96, 300 or 1000 pixels (the size rounded up; 1000 without a
    /// size), also while another source hides it.
    /// </summary>
    Task<CoverDeliveryResult> GetStoredAsync(
        Guid artistId,
        ArtistPictureKind kind,
        int? size,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Stores an uploaded picture (JPEG, PNG or WebP, recognized by its content), cropped to a square around its
    /// center and written anew without its metadata: as <c>artist.jpg</c> in the folder of the artist if it has a
    /// single folder of its own that can be written (see <see cref="IArtistPictureFolders"/>; the earlier picture goes
    /// to the trash, and the uploaded picture is removed from the data folder), otherwise as the uploaded picture of
    /// the artist in the data folder, replacing an earlier one. Either way a picture taken over from the online lookup
    /// is removed, so the artist keeps exactly one picture.
    /// </summary>
    Task<ArtistPictureUploadStatus> UploadAsync(
        Guid artistId,
        Stream content,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes the stored picture of the kind of the artist. Returns <c>false</c> if the artist does not exist; an
    /// artist without such a picture is fine.
    /// </summary>
    Task<bool> RemoveAsync(Guid artistId, ArtistPictureKind kind, CancellationToken cancellationToken = default);

    /// <summary>
    /// Restores an earlier picture of the folder of the artist (see <see cref="Images.Versions.IPictureVersions"/>)
    /// unchanged as <c>artist</c> picture in its folder. An explicit replacement like an upload: the pictures there are
    /// kept as checked copies first, so the current one can be restored again. A picture uploaded into the data
    /// folder stays.
    /// </summary>
    Task<ArtistPictureRestoreStatus> RestoreVersionAsync(
        Guid artistId,
        Guid versionId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Moves the uploaded pictures of artists that have no picture in their folder next to the media files (see
    /// <see cref="IArtistPictureFolders.MoveAsync"/>), unchanged and without replacing a file; a picture is removed
    /// from the data folder only once the library shows the new file. Returns how many moved. Runs on every start.
    /// </summary>
    Task<int> MoveUploadedToFoldersAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Gives the artists their one picture file with the fixed name (<c>artist.jpg</c>) once after the update to the
    /// fixed names of the pictures (see <see cref="Upgrades.ArtistPictureChoice"/>): a picture file with a name of
    /// earlier versions or the picture taken over from the online lookup is copied unchanged into the folder of the
    /// artist, without replacing a file. The earlier file stays; the clean-up of the library lists it as unused.
    /// Returns how many artists got their picture file; 0 once the upgrade is done.
    /// </summary>
    Task<int> UpgradeToFixedNamesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes the files of pictures that no longer exist, e.g. of artists that were removed by a scan.
    /// </summary>
    Task RemoveOrphansAsync(CancellationToken cancellationToken = default);
}
