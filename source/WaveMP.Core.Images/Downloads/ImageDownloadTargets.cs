using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using WaveMP.Core.Images.Options;

namespace WaveMP.Core.Images.Downloads;

/// <summary>
/// Where the downloads of pictures from addresses may connect to: only to addresses on the internet. Never to the
/// server itself and addresses no picture is served from: loopback, unspecified, link-local (e.g. the metadata
/// service of cloud servers at 169.254.169.254), multicast, broadcast and reserved addresses. The local network
/// (private IPv4 ranges, shared addresses of carriers and VPNs, the benchmark range, local IPv6 ranges) only with
/// <see cref="ImageDownloadOptions.AllowLocalNetwork"/>. IPv6 addresses that carry an IPv4 address (NAT64, 6to4 and
/// others) are judged by that address. Checked for every connection after the name was resolved, so redirects and
/// names that point to such an address are refused as well; through a proxy, the name of the target is resolved and
/// checked before the request goes to the proxy. A name that is refused, unknown or not resolved within
/// <see cref="ImageDownloadOptions.NameResolutionTime"/> fails once that time is over, so the time does not tell
/// whether a name exists in the network of the server.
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
    /// The HTTP handler of the downloads: connects only to allowed addresses and, if <paramref name="proxy"/> sends a
    /// request through a proxy, checks the target before. The proxy itself, set by the admin of the server (e.g. with
    /// <c>HTTPS_PROXY</c>), may be anywhere, also on the server or in the local network. Redirects are followed by
    /// <see cref="ImageDownloader"/>, which checks every address.
    /// </summary>
    public static HttpMessageHandler CreateHandler(ImageDownloadOptions options, IWebProxy? proxy)
    {
        bool allowLocalNetwork = options.AllowLocalNetwork;
        TimeSpan resolutionTime = options.NameResolutionTime;
        SocketsHttpHandler connections = new()
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
            AllowAutoRedirect = false,
            UseCookies = false,
            Credentials = null,
            UseProxy = proxy is not null,
            Proxy = proxy,
            ConnectCallback = (context, cancellationToken) =>
                ConnectAsync(context, allowLocalNetwork, resolutionTime, proxy, cancellationToken),
        };
        return new ProxiedTargetCheck(proxy, allowLocalNetwork, resolutionTime) { InnerHandler = connections };
    }

    /// <summary>
    /// Whether a download may connect to the address; the local network only if <paramref name="allowLocalNetwork"/>.
    /// </summary>
    public static bool IsAllowed(IPAddress address, bool allowLocalNetwork = false)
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
                _ => allowLocalNetwork || !IsLocalNetwork(bytes),
            };
        }

        return address.AddressFamily == AddressFamily.InterNetworkV6
            && !address.Equals(IPAddress.IPv6Any)
            && !address.IsIPv6LinkLocal
            && !address.IsIPv6Multicast
            && !address.Equals(_cloudMetadataV6)
            && (allowLocalNetwork || !(address.IsIPv6UniqueLocal || address.IsIPv6SiteLocal));
    }

    /// <summary>
    /// Whether the host of an address may be loaded before any name is resolved: a name of the server itself
    /// (<c>localhost</c>) or a literal address that <see cref="IsAllowed"/> refuses is not.
    /// </summary>
    public static bool IsAllowedHost(Uri url, bool allowLocalNetwork = false)
    {
        if (url.IsLoopback)
        {
            return false;
        }

        return url.HostNameType is not (UriHostNameType.IPv4 or UriHostNameType.IPv6)
            || (IPAddress.TryParse(url.DnsSafeHost, out IPAddress? address) && IsAllowed(address, allowLocalNetwork));
    }

    /// <summary>
    /// The addresses of a host that <paramref name="resolve"/> finds, if <see cref="IsAllowed"/> allows all of them.
    /// Otherwise, and if the name is unknown or not resolved within <paramref name="resolutionTime"/>, the download
    /// fails with an <see cref="HttpRequestException"/>, but only once <paramref name="resolutionTime"/> is over since
    /// the lookup started: a name of the local network is refused within milliseconds, while an unknown name may take
    /// seconds, so failing at once would tell which names exist there.
    /// </summary>
    internal static async Task<IPAddress[]> ResolveAllowedAsync(
        string host,
        bool allowLocalNetwork,
        TimeSpan resolutionTime,
        Func<string, CancellationToken, Task<IPAddress[]>> resolve,
        CancellationToken cancellationToken)
    {
        long started = Stopwatch.GetTimestamp();
        using (var bound = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
        {
            bound.CancelAfter(resolutionTime);
            try
            {
                // WaitAsync: a lookup that ignores the cancellation (e.g. of the system resolver) is not waited for.
                IPAddress[] addresses = await resolve(host, bound.Token).WaitAsync(bound.Token);
                if (addresses.Length > 0 && addresses.All(address => IsAllowed(address, allowLocalNetwork)))
                {
                    return addresses;
                }
            }
            catch (SocketException)
            {
                // An unknown name fails like a refused one.
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                // A lookup that takes too long fails like a refused one.
            }
        }

        TimeSpan rest = resolutionTime - Stopwatch.GetElapsedTime(started);
        if (rest > TimeSpan.Zero)
        {
            await Task.Delay(rest, cancellationToken);
        }

        throw new HttpRequestException("The address is not allowed for downloads of pictures or cannot be resolved.");
    }

    /// <summary>
    /// Opens a connection of the HTTP handler of the downloads: to the proxy as it is, to every other host only if
    /// none of its addresses is refused by <see cref="IsAllowed"/>.
    /// </summary>
    private static async ValueTask<Stream> ConnectAsync(
        SocketsHttpConnectionContext context,
        bool allowLocalNetwork,
        TimeSpan resolutionTime,
        IWebProxy? proxy,
        CancellationToken cancellationToken)
    {
        DnsEndPoint endPoint = context.DnsEndPoint;
        IPAddress[] addresses = IsProxy(context, proxy)
            ? await Dns.GetHostAddressesAsync(endPoint.Host, cancellationToken)
            : await ResolveAllowedAsync(
                endPoint.Host,
                allowLocalNetwork,
                resolutionTime,
                Dns.GetHostAddressesAsync,
                cancellationToken);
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

    /// <summary>
    /// Whether the connection goes to the proxy: requests through it connect to it, and the tunnel of an https
    /// request is opened with a request <c>CONNECT</c> to the proxy itself.
    /// </summary>
    private static bool IsProxy(SocketsHttpConnectionContext context, IWebProxy? proxy)
    {
        HttpRequestMessage request = context.InitialRequestMessage;
        Uri? proxyUri = request.Method == HttpMethod.Connect ? request.RequestUri : ProxyFor(proxy, request.RequestUri);
        return proxy is not null
            && proxyUri is not null
            && string.Equals(proxyUri.IdnHost, context.DnsEndPoint.Host, StringComparison.OrdinalIgnoreCase)
            && proxyUri.Port == context.DnsEndPoint.Port;
    }

    /// <summary>
    /// The proxy a request to the address goes through, or <c>null</c> if it connects directly.
    /// </summary>
    private static Uri? ProxyFor(IWebProxy? proxy, Uri? url)
    {
        if (proxy is null || url is null || proxy.IsBypassed(url))
        {
            return null;
        }

        Uri? proxyUri = proxy.GetProxy(url);
        return proxyUri is null || proxyUri == url ? null : proxyUri;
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

    /// <summary>
    /// Checks the target of a request that goes through a proxy, which connects to it instead of
    /// <see cref="ConnectAsync"/>: its name is resolved here and the request fails if an address is refused. The
    /// proxy resolves the name once more; a name that changes its address in between is the residual risk of
    /// downloads through a proxy.
    /// </summary>
    private sealed class ProxiedTargetCheck(IWebProxy? proxy, bool allowLocalNetwork, TimeSpan resolutionTime)
        : DelegatingHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            if (ProxyFor(proxy, request.RequestUri) is not null)
            {
                Uri url = request.RequestUri!;
                if (!IsAllowedHost(url, allowLocalNetwork))
                {
                    throw new HttpRequestException("The address is not allowed for downloads of pictures.");
                }

                await ResolveAllowedAsync(
                    url.DnsSafeHost,
                    allowLocalNetwork,
                    resolutionTime,
                    Dns.GetHostAddressesAsync,
                    cancellationToken);
            }

            return await base.SendAsync(request, cancellationToken);
        }
    }
}
