namespace WaveMP.Core.OnlineMetadata.Covers;

/// <summary>
/// Stores a cover from the online search for the own library, like every cover an admin sets (see
/// <see cref="Images.Covers.ILibraryCoverService"/>): next to the media files (<c>Song.jpg</c>, <c>cover.jpg</c> in the
/// folder of an album, <c>Title.album.jpg</c> in a folder with several albums), else in the data folder.
/// </summary>
public interface IOnlineCoverWriter
{
    /// <summary>
    /// Stores the picture as it is for the target. In the media folder, the pictures that would hide it are replaced (a
    /// checked copy of each is kept in the folder <c>library-images/replaced</c> of the data folder) and the folder is
    /// read again; a cover of the same album or song in the data folder is removed. Otherwise the picture becomes the
    /// cover of the album or song in the data folder, replacing an earlier one.
    /// </summary>
    Task<CoverSaveOutcome> SaveAsync(
        CoverTarget target,
        byte[] picture,
        Guid releaseId,
        CancellationToken cancellationToken = default);
}
