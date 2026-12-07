namespace WaveMP.Core.Lyrics.Versions;

/// <summary>
/// The earlier lyrics files of songs that admins replaced in the media folder (see
/// <see cref="Files.ILyricsFileArchive"/>). The earlier lyrics of a song are the files that were in the place of its
/// lyrics file: in its folder and with its base name and the extension <c>lrc</c>, without regard to case. A restore is
/// an explicit replacement like any other: the current lyrics file is kept as a checked copy first.
/// </summary>
public interface ILyricsVersions
{
    /// <summary>
    /// The earlier lyrics files of the song whose copies are still there, the latest first; <c>null</c> if the song
    /// does not exist.
    /// </summary>
    Task<IReadOnlyList<LyricsVersion>?> ListAsync(Guid trackId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Puts an earlier lyrics file of the song back, byte for byte. The copy that is restored stays in the data folder.
    /// </summary>
    Task<LyricsVersionRestoreStatus> RestoreAsync(
        Guid trackId,
        Guid versionId,
        CancellationToken cancellationToken = default);
}
