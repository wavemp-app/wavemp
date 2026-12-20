namespace WaveMP.Core.Images.Usages;

/// <summary>
/// A picture file of the media folder that counts as the picture of an album, a song or an artist.
/// </summary>
/// <param name="MediaFileId">Id of the file.</param>
/// <param name="SourceId">Id of the media source of the file.</param>
/// <param name="RelativePath">Path of the file relative to the folder of its source.</param>
/// <param name="Use">Whose picture it is.</param>
/// <param name="OwnerId">Id of the album, song or artist.</param>
public sealed record UsedPictureFile(
    Guid MediaFileId,
    Guid SourceId,
    string RelativePath,
    PictureUse Use,
    Guid OwnerId);

/// <summary>
/// A picture file of the media folder that counts for no album, song or artist, e.g. a second <c>front.jpg</c> or a
/// picture with a name of earlier versions (<c>folder.jpg</c>). The library never shows it.
/// </summary>
/// <param name="MediaFileId">Id of the file.</param>
/// <param name="SourceId">Id of the media source of the file.</param>
/// <param name="RelativePath">Path of the file relative to the folder of its source.</param>
/// <param name="Size">Size of the file in bytes.</param>
/// <param name="ModifiedAt">Time of the last change of the file.</param>
public sealed record UnusedPictureFile(
    Guid MediaFileId,
    Guid SourceId,
    string RelativePath,
    long Size,
    DateTimeOffset ModifiedAt);

/// <summary>
/// The picture files of the media folder, split into those that count and those that do not.
/// </summary>
public sealed record PictureFileUsage(IReadOnlyList<UsedPictureFile> Used, IReadOnlyList<UnusedPictureFile> Unused);
