namespace WaveMP.Core.Lyrics.Versions;

/// <summary>
/// The earlier lyrics of songs that admins replaced: lyrics files of the media folder and lyrics stored in the
/// database, because the folder of the song could not be written (see <see cref="Files.ILyricsFileArchive"/>). The
/// earlier lyrics of a song are those that were in the place of its lyrics file: in its folder and with its base name
/// and the extension <c>lrc</c>, without regard to case. A restore is an explicit replacement like any other: the
/// current lyrics are kept as a checked copy first.
/// </summary>
public interface ILyricsVersions
{
    /// <summary>
    /// The earlier lyrics of the song whose copies are still there, the latest first; <c>null</c> if the song does not
    /// exist.
    /// </summary>
    Task<IReadOnlyList<LyricsVersion>?> ListAsync(Guid trackId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Puts earlier lyrics of the song back, byte for byte: as its lyrics file, or in the database if its folder
    /// cannot be written. The copy that is restored stays in the data folder.
    /// </summary>
    Task<LyricsVersionRestoreStatus> RestoreAsync(
        Guid trackId,
        Guid versionId,
        CancellationToken cancellationToken = default);
}
