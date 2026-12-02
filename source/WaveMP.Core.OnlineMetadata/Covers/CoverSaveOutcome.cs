namespace WaveMP.Core.OnlineMetadata.Covers;

/// <summary>
/// Where a cover from the online search was stored.
/// </summary>
public enum CoverSaveOutcome
{
    /// <summary>
    /// No cover was asked for.
    /// </summary>
    None,

    /// <summary>
    /// Next to the media files: <c>Song.jpg</c> for a song, <c>cover.jpg</c> or <c>Title.album.jpg</c> in the folder of
    /// an album.
    /// </summary>
    MediaFolder,

    /// <summary>
    /// In the data folder, because the media folder cannot be written or has no unambiguous place for the cover. Only
    /// WaveMP shows it.
    /// </summary>
    DataFolder,

    /// <summary>
    /// Neither the media folder nor the data folder could be written.
    /// </summary>
    NotSaved,

    /// <summary>
    /// A picture in the media folder that the cover would replace could not be copied into the data folder and
    /// checked; the cover was not saved and nothing was replaced.
    /// </summary>
    BackupFailed,
}
