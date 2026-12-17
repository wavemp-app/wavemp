namespace WaveMP.Core.Images.Files;

/// <summary>
/// Writes pictures of the library next to the media files; the only way WaveMP writes pictures into the media folder.
/// A picture is first written under a hidden temporary name in its folder (the scan and the file watcher skip names
/// that start with a dot), read back and compared, and only then renamed.
/// <list type="bullet">
/// <item><see cref="AddAsync"/> never replaces a file. Every automatic process uses it: the scan, migrations, the move
/// of pictures from the data folder, online lookups and background jobs.</item>
/// <item><see cref="ReplaceAsync"/> is the one path for an explicit replacement by an admin (a new cover or picture,
/// also one chosen from the online search, or the restore of an earlier one). Every picture it replaces is first
/// copied into the data folder and checked byte by byte (see <see cref="IReplacedPictureArchive"/>); if that fails,
/// nothing in the media folder changes. The replaced pictures are then moved into the trash of the media folder (see
/// <see cref="Trash.Files.IMediaFileTrash"/>), never deleted; if that fails, nothing changes either.</item>
/// </list>
/// </summary>
public interface IMediaFolderPictures
{
    /// <summary>
    /// Adds the picture if no picture of the same base name (any picture extension, without regard to case) is in the
    /// folder; otherwise the folder stays as it is (<see cref="PictureWriteStatus.NameTaken"/>, or
    /// <see cref="PictureWriteStatus.AlreadyThere"/> if the file holds the same picture already).
    /// </summary>
    Task<PictureWriteResult> AddAsync(
        PictureTarget target,
        ReadOnlyMemory<byte> picture,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Writes the picture an admin chose explicitly and replaces the pictures of the same base name and of the
    /// competing base names, each kept as a checked copy in the data folder first;
    /// <see cref="PictureWriteStatus.BackupFailed"/> if a copy cannot be made or checked, then nothing changed.
    /// </summary>
    Task<PictureWriteResult> ReplaceAsync(
        PictureTarget target,
        ReadOnlyMemory<byte> picture,
        CancellationToken cancellationToken = default);
}
