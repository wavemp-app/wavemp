namespace WaveMP.Core.Lyrics.Files;

/// <summary>
/// Reads and writes lyrics files of the media sources. A file is written under a hidden temporary name in its folder
/// first, read back and compared, and only then renamed (see <see cref="Metadata.Files.MediaFolderFiles"/>).
/// <list type="bullet">
/// <item><see cref="CreateAsync"/> never replaces a file. Every automatic process uses it: the lyrics download job, the
/// song analysis and a download an admin starts.</item>
/// <item><see cref="ReplaceAsync"/> is the one path for an explicit replacement by an admin (lyrics chosen from the
/// online search, uploaded lyrics, the restore of an earlier version). The file it replaces is first copied into the
/// data folder and checked byte by byte (see <see cref="ILyricsFileArchive"/>); if that fails, nothing in the media
/// folder changes.</item>
/// </list>
/// </summary>
public interface ILyricsFileStore
{
    /// <summary>
    /// The text of a lyrics file, or <c>null</c> if it is missing, larger than allowed or cannot be read.
    /// </summary>
    /// <param name="sourceId">Id of the media source of the file.</param>
    /// <param name="relativePath">Path relative to the folder of the source with <c>/</c> as separator.</param>
    /// <param name="cancellationToken">Aborts reading.</param>
    Task<string?> ReadAsync(Guid sourceId, string relativePath, CancellationToken cancellationToken = default);

    /// <summary>
    /// The bytes of a lyrics file, or <c>null</c> if it is missing, larger than allowed or cannot be read.
    /// </summary>
    /// <param name="sourceId">Id of the media source of the file.</param>
    /// <param name="relativePath">Path relative to the folder of the source with <c>/</c> as separator.</param>
    /// <param name="cancellationToken">Aborts reading.</param>
    Task<byte[]?> ReadContentAsync(Guid sourceId, string relativePath, CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates a lyrics file with the content; an existing file (also one of the same name created in the meantime) is
    /// never replaced (<see cref="LyricsFileWriteStatus.Exists"/>).
    /// </summary>
    /// <param name="sourceId">Id of the media source of the file.</param>
    /// <param name="relativePath">Path relative to the folder of the source with <c>/</c> as separator.</param>
    /// <param name="content">The file, e.g. lyrics as UTF-8.</param>
    /// <param name="cancellationToken">Aborts writing.</param>
    Task<LyricsFileWriteStatus> CreateAsync(
        Guid sourceId,
        string relativePath,
        ReadOnlyMemory<byte> content,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Writes a lyrics file an admin chose explicitly and replaces an existing one, which is kept as a checked copy in
    /// the data folder first. Returns <see cref="LyricsFileWriteStatus.Created"/> once the file holds the content (also
    /// when it held it already, then nothing is kept), <see cref="LyricsFileWriteStatus.BackupFailed"/> if the old file
    /// could not be kept or changed while it was kept, and <see cref="LyricsFileWriteStatus.NotWritable"/> if the
    /// folder or the file is read-only; in both cases the old file stays as it was.
    /// </summary>
    /// <param name="sourceId">Id of the media source of the file.</param>
    /// <param name="relativePath">Path relative to the folder of the source with <c>/</c> as separator.</param>
    /// <param name="content">The file, e.g. lyrics as UTF-8.</param>
    /// <param name="cancellationToken">Aborts writing.</param>
    Task<LyricsFileWriteStatus> ReplaceAsync(
        Guid sourceId,
        string relativePath,
        ReadOnlyMemory<byte> content,
        CancellationToken cancellationToken = default);
}
