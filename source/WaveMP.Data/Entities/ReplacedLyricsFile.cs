namespace WaveMP.Data.Entities;

/// <summary>
/// A lyrics file of the media folder (<c>Song.lrc</c>) that an admin replaced explicitly: with lyrics chosen from the
/// online search, with uploaded lyrics or by restoring an earlier version. Before WaveMP replaced the file, it copied
/// it into the folder <c>lyrics/replaced</c> of the data folder and compared the copy byte by byte with the original.
/// The entry remembers where the file was, so the admin can list the earlier lyrics of a song and restore one. Entries
/// are never removed by WaveMP, and neither are the copies; the place is kept as source and path, not as a link to the
/// song, which may change with the next scan.
/// </summary>
public class ReplacedLyricsFile
{
    public Guid Id { get; set; }

    /// <summary>
    /// The media source the file was in.
    /// </summary>
    public required Guid SourceId { get; set; }

    /// <summary>
    /// The folder of the file relative to the folder of the source, separated by <c>/</c>; empty for the folder of the
    /// source itself.
    /// </summary>
    public required string DirectoryPath { get; set; }

    /// <summary>
    /// The name the file had in the media folder, e.g. <c>Song.lrc</c>.
    /// </summary>
    public required string FileName { get; set; }

    /// <summary>
    /// The path of the copy relative to the folder <c>lyrics/replaced</c> of the data folder, separated by <c>/</c>,
    /// e.g. <c>20261207T101500-0193…/Song.lrc</c>.
    /// </summary>
    public required string CopyPath { get; set; }

    /// <summary>
    /// Size of the file in bytes.
    /// </summary>
    public required long Size { get; set; }

    /// <summary>
    /// SHA-256 of the content as lowercase hexadecimal digits, to find a damaged copy before it is restored.
    /// </summary>
    public required string Sha256 { get; set; }

    /// <summary>
    /// When the file was replaced.
    /// </summary>
    public required DateTimeOffset ReplacedAt { get; set; }
}
