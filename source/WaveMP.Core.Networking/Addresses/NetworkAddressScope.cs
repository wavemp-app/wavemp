namespace WaveMP.Core.Networking.Addresses;

/// <summary>
/// Where an IP address leads, as <see cref="NetworkAddresses.ScopeOf"/> judges it for requests of the server to
/// addresses that users enter or that answers name.
/// </summary>
public enum NetworkAddressScope
{
    /// <summary>
    /// An address on the internet.
    /// </summary>
    Internet,

    /// <summary>
    /// An address of the local network: the private IPv4 ranges 10/8, 172.16/12 and 192.168/16 (also of the Docker
    /// networks), the shared addresses of carriers and VPNs 100.64/10, the benchmark range 198.18/15 and the local IPv6
    /// ranges fc00::/7 and fec0::/10.
    /// </summary>
    LocalNetwork,

    /// <summary>
    /// An address that is never the target of such a request: loopback (the server itself), unspecified ("this
    /// network", 0.0.0.0/8 and ::), link-local (169.254/16 and fe80::/10, with the metadata service of cloud servers at
    /// 169.254.169.254), multicast, broadcast and reserved (224/4, 240/4, ff00::/8), the metadata service of cloud
    /// servers in IPv6 (fd00:ec2::254) and addresses of other families than IPv4 and IPv6.
    /// </summary>
    Special,
}
