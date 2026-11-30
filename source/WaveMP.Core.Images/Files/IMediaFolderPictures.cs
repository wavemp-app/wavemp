namespace WaveMP.Core.Images.Files;

/// <summary>
/// Writes pictures of the library next to the media files. A picture is first written under a hidden temporary name
/// in its folder (the scan and the file watcher skip names that start with a dot), read back and compared, and only
/// then renamed; a file of the media folder is never replaced without a checked copy in the data folder.
/// </summary>
public interface IMediaFolderPictures
{
    Task<PictureWriteResult> WriteAsync(
        PictureTarget target,
        ReadOnlyMemory<byte> picture,
        PictureWriteMode mode,
        CancellationToken cancellationToken = default);
}
