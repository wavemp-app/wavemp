using WaveMP.Data.Entities;

namespace WaveMP.Core.Lyrics.Files;

/// <summary>
/// Keeps the lyrics files of the media folder that an admin replaces, through the shared path of checked copies of
/// the replaced pictures (<see cref="Metadata.Files.VerifiedCopies"/>): each is copied into a new folder of
/// <c>lyrics/replaced</c> in the data folder, the copy is compared byte by byte with the original and recorded as
/// <see cref="ReplacedLyricsFile"/>, so it can be listed and restored. Copies are never removed by WaveMP.
/// </summary>
public interface ILyricsFileArchive
{
    /// <summary>
    /// Copies a lyrics file and records it. Returns the entry only when the copy is in place, equal to the original and
    /// recorded; otherwise <c>null</c>, nothing is recorded, the copy made by this call is removed again (the original
    /// is untouched) and the file must not be replaced.
    /// </summary>
    /// <param name="sourceId">The media source of the file.</param>
    /// <param name="directoryPath">The folder relative to the folder of the source.</param>
    /// <param name="fullPath">The full path of the lyrics file.</param>
    Task<ReplacedLyricsFile?> KeepAsync(Guid sourceId, string directoryPath, string fullPath);

    /// <summary>
    /// Whether the copy of a replaced lyrics file is still in the data folder.
    /// </summary>
    bool Exists(ReplacedLyricsFile file);

    /// <summary>
    /// The content of the copy of a replaced lyrics file, checked against its recorded size and SHA-256; <c>null</c> if
    /// the copy is gone, damaged or cannot be read.
    /// </summary>
    Task<byte[]?> ReadAsync(ReplacedLyricsFile file, CancellationToken cancellationToken = default);
}
