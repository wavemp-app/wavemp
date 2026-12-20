using System.Diagnostics.CodeAnalysis;

namespace WaveMP.Core.Images.Covers;

/// <summary>
/// The album or the song a cover belongs to; exactly one of both is set.
/// </summary>
/// <param name="AlbumId">The album of an album cover.</param>
/// <param name="TrackId">The song of a song cover.</param>
public sealed record LibraryCoverOwner(Guid? AlbumId, Guid? TrackId)
{
    public static LibraryCoverOwner Album(Guid albumId)
    {
        return new LibraryCoverOwner(albumId, null);
    }

    public static LibraryCoverOwner Track(Guid trackId)
    {
        return new LibraryCoverOwner(null, trackId);
    }
}

/// <summary>
/// Where a picture of the library is kept.
/// </summary>
public enum LibraryImageStorage
{
    /// <summary>
    /// Next to the media files, where every player finds it.
    /// </summary>
    MediaFolder,

    /// <summary>
    /// In the data folder of WaveMP, because the media folder cannot be written or has no unambiguous place for it.
    /// </summary>
    DataFolder,
}

/// <summary>
/// What happened to a new cover.
/// </summary>
public enum LibraryCoverSaveStatus
{
    Saved,

    /// <summary>
    /// The album or the song does not exist.
    /// </summary>
    NotFound,

    /// <summary>
    /// The content is no JPEG, PNG or WebP picture.
    /// </summary>
    UnsupportedFormat,

    /// <summary>
    /// The picture cannot be decoded.
    /// </summary>
    Unreadable,

    /// <summary>
    /// Pictures cannot be processed or stored: ffmpeg is missing or neither folder can be written.
    /// </summary>
    Unavailable,

    /// <summary>
    /// A picture in the media folder that the new one would replace could not be copied into the data folder and
    /// checked; nothing was changed.
    /// </summary>
    BackupFailed,

    /// <summary>
    /// Only <see cref="ILibraryCoverService.AddAsync"/>: a file with the fixed name of the picture holds another
    /// picture, which stays; the next scan shows it.
    /// </summary>
    NameTaken,

    /// <summary>
    /// Only <see cref="ITrackOwnCoverService.KeepEmbeddedAsync"/>: the own cover of the song is no embedded picture.
    /// </summary>
    NoEmbeddedCover,

    /// <summary>
    /// The earlier picture to restore does not exist for the album or song, or its copy is gone.
    /// </summary>
    VersionNotFound,

    /// <summary>
    /// The copy of the earlier picture to restore is damaged; it is not restored.
    /// </summary>
    VersionDamaged,
}

/// <summary>
/// The outcome of setting a cover.
/// </summary>
/// <param name="Status">What happened.</param>
/// <param name="Storage">Where the cover is kept, once saved.</param>
public sealed record LibraryCoverSaveResult(LibraryCoverSaveStatus Status, LibraryImageStorage? Storage = null)
{
    public static LibraryCoverSaveResult Failed(LibraryCoverSaveStatus status)
    {
        return new LibraryCoverSaveResult(status);
    }

    public static LibraryCoverSaveResult SavedIn(LibraryImageStorage storage)
    {
        return new LibraryCoverSaveResult(LibraryCoverSaveStatus.Saved, storage);
    }
}

/// <summary>
/// A picture decoded for covers (see <see cref="ILibraryCoverService.PrepareAsync"/>), or why it cannot be one.
/// </summary>
/// <param name="Content">The picture as JPEG; <c>null</c> if it failed.</param>
/// <param name="Failure">Why the picture cannot be a cover: <see cref="LibraryCoverSaveStatus.UnsupportedFormat"/>,
/// <see cref="LibraryCoverSaveStatus.Unreadable"/> or <see cref="LibraryCoverSaveStatus.Unavailable"/>.</param>
public sealed record LibraryCoverPicture(byte[]? Content, LibraryCoverSaveStatus? Failure = null)
{
    [MemberNotNullWhen(true, nameof(Content))]
    public bool IsReady => Content is not null;
}
