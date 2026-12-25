namespace WaveMP.Service.Proxies;

/// <summary>
/// The reverse proxies in front of WaveMP (configuration section <see cref="SectionName"/>, e.g. the environment
/// variable <c>ReverseProxy__TrustedProxies</c>). Only a request that comes from one of them may name the address of
/// its client in <c>X-Forwarded-For</c>; every other request keeps the address it came from, so no client can pose as
/// another one.
/// </summary>
public sealed class ReverseProxyOptions
{
    public const string SectionName = "ReverseProxy";

    /// <summary>
    /// The addresses (e.g. <c>172.18.0.5</c>) and networks (e.g. <c>172.18.0.0/16</c>) of the trusted proxies,
    /// separated by commas, semicolons or spaces (see <see cref="TrustedProxyNetworks"/>); none by default. The server
    /// itself (loopback) is always trusted.
    /// </summary>
    public string? TrustedProxies { get; set; }
}
