namespace WaveMP.Core.StreamingServices.AppleMusic;

/// <summary>
/// The official addresses of Apple Music.
/// </summary>
public static class AppleMusicEndpoints
{
    /// <summary>
    /// Base address of the Apple Music API; paths are relative to it.
    /// </summary>
    public static readonly Uri Api = new("https://api.music.apple.com/v1/");

    /// <summary>
    /// A request of the Apple Music API that only needs a developer token and changes nothing: the storefront of the
    /// United States. The test of the key asks it.
    /// </summary>
    public static readonly Uri TestRequest = new("https://api.music.apple.com/v1/storefronts/us");
}
