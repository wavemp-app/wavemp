namespace WaveMP.Core.Images.Options;

/// <summary>
/// Limits of loading a picture from an address an admin or the owner of a playlist entered, from the section
/// <see cref="SectionName"/>.
/// </summary>
public sealed class ImageDownloadOptions
{
    public const string SectionName = "ImageDownloads";

    /// <summary>
    /// How long the whole download may take, redirects included.
    /// </summary>
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(20);

    /// <summary>
    /// Largest picture in bytes (10 MiB, like an upload).
    /// </summary>
    public long MaxBytes { get; set; } = 10L * 1024 * 1024;

    /// <summary>
    /// How many redirects are followed at most.
    /// </summary>
    public int MaxRedirects { get; set; } = 3;
}
