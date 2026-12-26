using System.Net;
using System.Net.Sockets;

namespace WaveMP.Core.Networking.Addresses;

/// <summary>
/// The rules of the IP addresses that requests of the server may connect to, shared by every request to an address that
/// a user entered or an answer named (downloads of pictures, media servers): <see cref="ScopeOf"/> tells the internet
/// from the local network and from addresses that are never a target. IPv6 addresses that carry an IPv4 address (NAT64,
/// 6to4 and others) are judged by that address.
/// </summary>
public static class NetworkAddresses
{
    /// <summary>
    /// The metadata service of cloud servers in IPv6, inside the range of local addresses.
    /// </summary>
    private static readonly IPAddress _cloudMetadataV6 = IPAddress.Parse("fd00:ec2::254");

    /// <summary>
    /// The first four bytes of the well-known prefix of NAT64, 64:ff9b::/96.
    /// </summary>
    private static readonly byte[] _nat64Prefix = [0x00, 0x64, 0xff, 0x9b];

    /// <summary>
    /// Where the address leads (see <see cref="NetworkAddressScope"/>).
    /// </summary>
    public static NetworkAddressScope ScopeOf(IPAddress address)
    {
        ArgumentNullException.ThrowIfNull(address);
        if (EmbeddedIPv4(address) is { } embedded)
        {
            address = embedded;
        }

        if (IPAddress.IsLoopback(address))
        {
            return NetworkAddressScope.Special;
        }

        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            byte[] bytes = address.GetAddressBytes();
            return bytes[0] switch
            {
                // "This network", with the unspecified address 0.0.0.0.
                0 => NetworkAddressScope.Special,
                169 when bytes[1] == 254 => NetworkAddressScope.Special,

                // Multicast (224/4), reserved (240/4) and broadcast.
                >= 224 => NetworkAddressScope.Special,
                _ => IsLocalNetwork(bytes) ? NetworkAddressScope.LocalNetwork : NetworkAddressScope.Internet,
            };
        }

        if (address.AddressFamily != AddressFamily.InterNetworkV6
            || address.Equals(IPAddress.IPv6Any)
            || address.IsIPv6LinkLocal
            || address.IsIPv6Multicast
            || address.Equals(_cloudMetadataV6))
        {
            return NetworkAddressScope.Special;
        }

        return address.IsIPv6UniqueLocal || address.IsIPv6SiteLocal
            ? NetworkAddressScope.LocalNetwork
            : NetworkAddressScope.Internet;
    }

    /// <summary>
    /// The address as it is judged and compared with others: the IPv4 address an IPv6 address carries (see
    /// <see cref="EmbeddedIPv4"/>), otherwise the address without the scope of an IPv6 address (e.g. <c>%eth0</c>).
    /// </summary>
    public static IPAddress Normalize(IPAddress address)
    {
        ArgumentNullException.ThrowIfNull(address);
        if (EmbeddedIPv4(address) is { } embedded)
        {
            return embedded;
        }

        return address.AddressFamily == AddressFamily.InterNetworkV6 && address.ScopeId != 0
            ? new IPAddress(address.GetAddressBytes())
            : address;
    }

    /// <summary>
    /// The IPv4 address an IPv6 address carries, which the network may translate it to: IPv4-mapped (::ffff:0:0/96),
    /// NAT64 (64:ff9b::/96), IPv4-compatible (::/96; :: and ::1 become 0.0.0.0 and 0.0.0.1, which are refused as
    /// well) and 6to4 (2002::/16); <c>null</c> for other addresses.
    /// </summary>
    public static IPAddress? EmbeddedIPv4(IPAddress address)
    {
        ArgumentNullException.ThrowIfNull(address);
        if (address.AddressFamily != AddressFamily.InterNetworkV6)
        {
            return null;
        }

        if (address.IsIPv4MappedToIPv6)
        {
            return address.MapToIPv4();
        }

        ReadOnlySpan<byte> bytes = address.GetAddressBytes();
        if (bytes[0] == 0x20 && bytes[1] == 0x02)
        {
            return new IPAddress(bytes[2..6]);
        }

        bool isNat64 = bytes[..4].SequenceEqual(_nat64Prefix) && !bytes[4..12].ContainsAnyExcept((byte)0);
        bool isCompatible = !bytes[..12].ContainsAnyExcept((byte)0);
        return isNat64 || isCompatible ? new IPAddress(bytes[12..]) : null;
    }

    /// <summary>
    /// Whether an IPv4 address is in the local network: the private ranges 10/8, 172.16/12 and 192.168/16 (also of
    /// the Docker networks), the shared addresses of carriers and VPNs 100.64/10 and the benchmark range 198.18/15.
    /// </summary>
    private static bool IsLocalNetwork(byte[] bytes)
    {
        return bytes[0] switch
        {
            10 => true,
            100 => (bytes[1] & 0xC0) == 64,
            172 => (bytes[1] & 0xF0) == 16,
            192 => bytes[1] == 168,
            198 => (bytes[1] & 0xFE) == 18,
            _ => false,
        };
    }
}
