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
    /// How long resolving the name of a host may take. A name that is unknown, takes longer or points to a refused
    /// address fails only once this time is over, all of them at the same time, so the time of the answer does not
    /// tell which names exist in the network of the server. Names of hosts on the internet go on at once.
    /// </summary>
    public TimeSpan NameResolutionTime { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Largest picture in bytes (10 MiB, like an upload).
    /// </summary>
    public long MaxBytes { get; set; } = 10L * 1024 * 1024;

    /// <summary>
    /// How many redirects are followed at most.
    /// </summary>
    public int MaxRedirects { get; set; } = 3;

    /// <summary>
    /// Whether pictures may also be loaded from the local network (private IPv4 ranges, shared addresses of carriers
    /// and VPNs, local IPv6 ranges), e.g. from other devices at home. Off by default: otherwise every profile that may
    /// load a picture for its playlist could reach the hosts of the local network and the Docker network of the
    /// server through it. The server itself and link-local addresses stay refused either way.
    /// </summary>
    public bool AllowLocalNetwork { get; set; }
}
