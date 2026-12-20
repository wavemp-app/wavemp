using WaveMP.Data.Entities;

namespace WaveMP.Core.Lyrics.Files;

/// <summary>
/// Keeps the lyrics files of the media folder that an admin replaces, through the shared path of checked copies of
/// the replaced pictures (<see cref="Metadata.Files.VerifiedCopies"/>): each is copied into a new folder of
/// <c>lyrics/replaced</c> in the data folder, the copy is compared byte by byte with the original and recorded as
/// <see cref="ReplacedLyricsFile"/>, so it can be listed and restored. Lyrics stored in the database, because the
/// folder of their song could not be written, are kept the same way before they are replaced. Copies are only removed
/// by the clean-up of the library that an admin confirms.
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
    /// Writes lyrics of a song that are stored in the database (its folder could not be written) as a file and records
    /// it like a replaced lyrics file, with the origin <see cref="ReplacedLyricsOrigin.Database"/>. Returns the entry
    /// only when the copy is in place, equal to the content and recorded; otherwise <c>null</c>, nothing is recorded,
    /// the copy made by this call is removed again and the stored lyrics must not be replaced.
    /// </summary>
    /// <param name="sourceId">The media source of the song.</param>
    /// <param name="directoryPath">The folder of the song relative to the folder of the source.</param>
    /// <param name="fileName">The name the lyrics file of the song would have, e.g. <c>Song.lrc</c>.</param>
    /// <param name="content">The stored lyrics, as UTF-8.</param>
    Task<ReplacedLyricsFile?> KeepStoredAsync(
        Guid sourceId,
        string directoryPath,
        string fileName,
        ReadOnlyMemory<byte> content);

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
