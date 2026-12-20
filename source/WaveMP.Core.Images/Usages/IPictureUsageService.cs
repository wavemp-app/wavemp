namespace WaveMP.Core.Images.Usages;

/// <summary>
/// Names the picture files of the media folder that count: exactly one per album (its picture with the fixed name),
/// per song (its picture with the base name of the song) and per artist (<c>artist.jpg</c> in its folder). Every other
/// picture file is unused; the clean-up of the library offers them for deletion. Embedded pictures and pictures in the
/// data folder are no files of the media folder and are not listed.
/// </summary>
public interface IPictureUsageService
{
    /// <summary>
    /// The picture files of the media folder as the last scan found them, split into used and unused, each ordered by
    /// source and path.
    /// </summary>
    Task<PictureFileUsage> GetAsync(CancellationToken cancellationToken = default);
}
