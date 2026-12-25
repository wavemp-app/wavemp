using System.Net;
using System.Net.Sockets;

namespace WaveMP.Core.Images.Downloads;

/// <summary>
/// Where the downloads of pictures from addresses may connect to: everywhere, also into the local network (pictures
/// from other devices at home), except the server itself and addresses no picture is served from: loopback,
/// unspecified, link-local (e.g. the metadata service of cloud servers at 169.254.169.254), multicast, broadcast and
/// reserved addresses. Checked for every connection after the name was resolved, so redirects and names that point to
/// such an address are refused as well.
/// </summary>
internal static class ImageDownloadTargets
{
    /// <summary>
    /// The metadata service of cloud servers in IPv6, inside the range of local addresses.
    /// </summary>
    private static readonly IPAddress _cloudMetadataV6 = IPAddress.Parse("fd00:ec2::254");

    /// <summary>
    /// Whether a download may connect to the address.
    /// </summary>
    public static bool IsAllowed(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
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
