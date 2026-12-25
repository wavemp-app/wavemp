using System.Net;
using System.Net.Sockets;

namespace WaveMP.Core.Images.Downloads;

/// <summary>
/// Where the downloads of pictures from addresses may connect to: everywhere, also into the local network (pictures
/// from other devices at home), except the server itself and addresses no picture is served from: loopback,
/// unspecified, link-local (e.g. the metadata service of cloud servers at 169.254.169.254), multicast, broadcast and
/// reserved addresses. IPv6 addresses that carry an IPv4 address (NAT64, 6to4 and others) are judged by that address.
/// Checked for every connection after the name was resolved, so redirects and names that point to such an address
/// are refused as well.
/// </summary>
internal static class ImageDownloadTargets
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
    /// Whether a download may connect to the address.
    /// </summary>
    public static bool IsAllowed(IPAddress address)
    {
        if (EmbeddedIPv4(address) is { } embedded)
        {
            address = embedded;
        }

        if (IPAddress.IsLoopback(address))
        {
            return false;
        }

        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            byte[] bytes = address.GetAddressBytes();
            return bytes[0] switch
            {
                // "This network", with the unspecified address 0.0.0.0.
                0 => false,
                169 when bytes[1] == 254 => false,
                // Multicast (224/4), reserved (240/4) and broadcast.
                >= 224 => false,
                _ => true,
            };
        }

        return address.AddressFamily == AddressFamily.InterNetworkV6
            && !address.Equals(IPAddress.IPv6Any)
            && !address.IsIPv6LinkLocal
            && !address.IsIPv6Multicast
            && !address.Equals(_cloudMetadataV6);
    }

    /// <summary>
    /// The IPv4 address an IPv6 address carries, which the network may translate it to: IPv4-mapped (::ffff:0:0/96),
    /// NAT64 (64:ff9b::/96), IPv4-compatible (::/96; :: and ::1 become 0.0.0.0 and 0.0.0.1, which are refused as
    /// well) and 6to4 (2002::/16).
    /// </summary>
    private static IPAddress? EmbeddedIPv4(IPAddress address)
    {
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
    /// Whether the host of an address may be loaded before any name is resolved: a name of the server itself
    /// (<c>localhost</c>) or a literal address that <see cref="IsAllowed"/> refuses is not. Also applies when the
    /// downloads go through a proxy, which then connects instead of <see cref="ConnectAsync"/>.
    /// </summary>
    public static bool IsAllowedHost(Uri url)
    {
        if (url.IsLoopback)
        {
            return false;
        }

        return url.HostNameType is not (UriHostNameType.IPv4 or UriHostNameType.IPv6)
            || (IPAddress.TryParse(url.DnsSafeHost, out IPAddress? address) && IsAllowed(address));
    }

    /// <summary>
    /// Opens the connection of the HTTP handler of the downloads: resolves the host and connects only if none of its
    /// addresses is refused by <see cref="IsAllowed"/>.
    /// </summary>
    public static async ValueTask<Stream> ConnectAsync(
        SocketsHttpConnectionContext context,
        CancellationToken cancellationToken)
    {
        DnsEndPoint endPoint = context.DnsEndPoint;
        IPAddress[] addresses = await Dns.GetHostAddressesAsync(endPoint.Host, cancellationToken);
        if (addresses.Length == 0 || !addresses.All(IsAllowed))
        {
            throw new HttpRequestException("The address is not allowed for downloads of pictures.");
        }

        Socket socket = new(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(addresses, endPoint.Port, cancellationToken);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }
}
