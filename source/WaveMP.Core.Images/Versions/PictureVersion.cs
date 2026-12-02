namespace WaveMP.Core.Images.Versions;

/// <summary>
/// An earlier picture of an album, a song or an artist that an admin replaced, kept as a checked copy in the data
/// folder.
/// </summary>
/// <param name="Id">Id of the copy.</param>
/// <param name="FileName">The name the picture had in the media folder.</param>
/// <param name="ReplacedAt">When it was replaced.</param>
/// <param name="Size">Size in bytes.</param>
/// <param name="IsCurrent">Whether a picture of the album, song or artist in the media folder has the same content
/// right now, e.g. after the copy was restored.</param>
public sealed record PictureVersion(Guid Id, string FileName, DateTimeOffset ReplacedAt, long Size, bool IsCurrent);

/// <summary>
/// The content of an earlier picture.
/// </summary>
/// <param name="Content">The picture as it was in the media folder.</param>
/// <param name="ContentType">Its type, recognized by its content; <c>application/octet-stream</c> for other
/// formats.</param>
/// <param name="ReplacedAt">When it was replaced.</param>
public sealed record PictureVersionContent(byte[] Content, string ContentType, DateTimeOffset ReplacedAt);

/// <summary>
/// Whether an earlier picture of an owner can be read for a restore.
/// </summary>
public enum PictureVersionReadStatus
{
    Found,

    /// <summary>
    /// The album, song or artist does not exist.
    /// </summary>
    OwnerNotFound,

    /// <summary>
    /// There is no such earlier picture of the owner, or its copy is gone.
    /// </summary>
    NotFound,

    /// <summary>
    /// The copy differs from the picture that was replaced (its size or SHA-256); it is not restored.
    /// </summary>
    Damaged,
}

/// <summary>
/// An earlier picture of an owner read for a restore.
/// </summary>
public sealed record PictureVersionRead(PictureVersionReadStatus Status, byte[]? Content = null);
