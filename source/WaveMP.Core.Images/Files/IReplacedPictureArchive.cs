using WaveMP.Data.Entities;

namespace WaveMP.Core.Images.Files;

/// <summary>
/// Keeps the pictures of the media folder that an admin replaces: each is copied into a new folder of
/// <c>library-images/replaced</c> in the data folder, the copy is compared byte by byte with the original and recorded
/// as <see cref="ReplacedPicture"/>, so it can be listed and restored. Copies are only removed by the clean-up of the
/// library that an admin confirms.
/// </summary>
public interface IReplacedPictureArchive
{
    /// <summary>
    /// Copies the pictures of one folder of the media folder and records them. Returns <c>true</c> only when every
    /// copy is in place, equal to its original and recorded; otherwise nothing is recorded, the copies made by this
    /// call are removed again (their originals are untouched) and the pictures must not be replaced.
    /// </summary>
    /// <param name="sourceId">The media source of the folder.</param>
    /// <param name="directoryPath">The folder relative to the folder of the source.</param>
    /// <param name="pictures">The full paths of the pictures, all in that folder.</param>
    Task<bool> KeepAsync(Guid sourceId, string directoryPath, IReadOnlyList<string> pictures);

    /// <summary>
    /// Whether the copy of a replaced picture is still in the data folder.
    /// </summary>
    bool Exists(ReplacedPicture picture);

    /// <summary>
    /// The content of the copy of a replaced picture, checked against its recorded size and SHA-256; <c>null</c> if
    /// the copy is gone or damaged.
    /// </summary>
    Task<byte[]?> ReadAsync(ReplacedPicture picture, CancellationToken cancellationToken = default);

    /// <summary>
    /// The SHA-256 of a content as lowercase hexadecimal digits, as recorded with each copy.
    /// </summary>
    static string HashOf(ReadOnlySpan<byte> content)
    {
        return WaveMP.Core.Metadata.Files.VerifiedCopies.HashOf(content);
    }
}
