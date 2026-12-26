using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using WaveMP.Core.Images.Options;
using WaveMP.Core.Networking.Addresses;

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
        NetworkAddressScope scope = NetworkAddresses.ScopeOf(address);
        return scope == NetworkAddressScope.Internet
            || (allowLocalNetwork && scope == NetworkAddressScope.LocalNetwork);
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
