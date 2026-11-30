using WaveMP.Core.Images.Covers;
using WaveMP.Core.Images.Files;

namespace WaveMP.Core.Images.Placements;

/// <summary>
/// Finds the places of the pictures of the library in the media folder from the library and its settings, by the
/// rules of <see cref="LibraryImagePlaces"/>.
/// </summary>
public interface ILibraryImageTargets
{
    /// <summary>
    /// The places a cover may take, the preferred first; empty if there is no unambiguous place, <c>null</c> if the
    /// album or song does not exist.
    /// </summary>
    Task<IReadOnlyList<PictureTarget>?> ForCoverAsync(
        LibraryCoverOwner owner,
        string extension,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The place of the picture of an artist, or <c>null</c> if the artist has no single folder of its own.
    /// </summary>
    Task<PictureTarget?> ForArtistAsync(
        Guid artistId,
        string extension,
        CancellationToken cancellationToken = default);
}
