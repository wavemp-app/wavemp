namespace WaveMP.Data.Entities;

/// <summary>
/// A picture of the media folder (a cover of an album or a song, a picture of an artist) that an admin replaced with a
/// new one. Before WaveMP replaced or removed the file, it copied it into the folder <c>library-images/replaced</c> of
/// the data folder and compared the copy byte by byte with the original. The entry remembers where the picture was, so
/// the admin can list the earlier pictures of an album, a song or an artist and restore one. Entries and copies are
/// only removed by the clean-up of the library that an admin confirms; the place is kept as source and path, not as
/// a link to the album, song or artist, which may change with the next scan. The place follows the files when the
/// organizer or a scan moves a song or a folder (see <see cref="Repositories.ReplacedFilesMove"/>).
/// </summary>
public class ReplacedPicture
{
    public Guid Id { get; set; }

    /// <summary>
    /// The media source the picture was in.
    /// </summary>
    public required Guid SourceId { get; set; }

    /// <summary>
    /// The folder of the picture relative to the folder of the source, separated by <c>/</c>; empty for the folder of
    /// the source itself.
    /// </summary>
    public required string DirectoryPath { get; set; }

    /// <summary>
    /// The name the picture had in the media folder, e.g. <c>cover.png</c>.
    /// </summary>
    public required string FileName { get; set; }

    /// <summary>
    /// The path of the copy relative to the folder <c>library-images/replaced</c> of the data folder, separated by
    /// <c>/</c>, e.g. <c>20261202T101500-0193…/cover.png</c>.
    /// </summary>
    public required string CopyPath { get; set; }

    /// <summary>
    /// Size of the picture in bytes.
    /// </summary>
    public required long Size { get; set; }

    /// <summary>
    /// SHA-256 of the content as lowercase hexadecimal digits, to find a damaged copy before it is restored.
    /// </summary>
    public required string Sha256 { get; set; }

    /// <summary>
    /// When the picture was replaced.
    /// </summary>
    public required DateTimeOffset ReplacedAt { get; set; }
}
