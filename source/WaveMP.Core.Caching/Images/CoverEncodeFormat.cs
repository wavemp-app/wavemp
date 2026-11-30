namespace WaveMP.Core.Caching.Images;

/// <summary>
/// The format of a converted picture.
/// </summary>
public enum CoverEncodeFormat
{
    /// <summary>
    /// WebP, for the pictures of the cache and the pictures WaveMP keeps in its data folder.
    /// </summary>
    WebP,

    /// <summary>
    /// JPEG, for pictures written next to the media files, which every player reads.
    /// </summary>
    Jpeg,
}
