namespace WaveMP.Core.ArtistPictures.Pictures;

/// <summary>
/// Writes pictures of artists into their folders in the media folder (<c>artist.jpg</c>, see
/// <see cref="Images.Placements.LibraryImagePlaces"/>), where every player finds them, and reads the folder again.
/// </summary>
public interface IArtistPictureFolders
{
    /// <summary>
    /// Writes a picture an admin added anew as square JPEG <c>artist.jpg</c> into the folder of the artist, replacing
    /// the artist pictures there (each kept as a checked copy in the data folder first).
    /// <see cref="ArtistPictureFolderStatus.NoPlace"/> if the artist has no single folder of its own or the folder
    /// cannot be written, <see cref="ArtistPictureFolderStatus.BackupFailed"/> if a copy cannot be made; then nothing
    /// changed.
    /// </summary>
    Task<ArtistPictureFolderStatus> UploadAsync(
        Guid artistId,
        ReadOnlyMemory<byte> picture,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Copies a stored picture unchanged into the folder of the artist under the artist picture name with the
    /// extension of its format, without replacing any file. <see cref="ArtistPictureFolderStatus.Written"/> only if the
    /// library shows the new file as the picture of the artist afterwards.
    /// </summary>
    Task<ArtistPictureFolderStatus> MoveAsync(
        Guid artistId,
        byte[] picture,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Writes an earlier picture of the artist unchanged into its folder under the artist picture name with the
    /// extension of its format, replacing the artist pictures there (each kept as a checked copy in the data folder
    /// first). An explicit replacement like <see cref="UploadAsync"/>.
    /// </summary>
    Task<ArtistPictureFolderStatus> RestoreAsync(
        Guid artistId,
        byte[] picture,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// What happened to a picture of an artist in the media folder.
/// </summary>
public enum ArtistPictureFolderStatus
{
    /// <summary>
    /// The picture lies in the folder of the artist and the library shows it.
    /// </summary>
    Written,

    /// <summary>
    /// There is no place in the media folder: no single folder of the artist, a file of the name, a folder that
    /// cannot be written, or a format the library does not read. Nothing changed.
    /// </summary>
    NoPlace,

    /// <summary>
    /// The content is no JPEG, PNG or WebP picture.
    /// </summary>
    UnsupportedFormat,

    /// <summary>
    /// The picture cannot be decoded.
    /// </summary>
    Unreadable,

    /// <summary>
    /// Pictures cannot be converted right now (ffmpeg is missing).
    /// </summary>
    Unavailable,

    /// <summary>
    /// A picture in the folder that the new one would replace could not be copied into the data folder and checked;
    /// nothing changed.
    /// </summary>
    BackupFailed,
}
