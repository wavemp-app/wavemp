using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using WaveMP.Core.Networking.Addresses;

namespace WaveMP.Core.StreamingServices.MediaServers;

/// <summary>
/// Where the requests to media servers may connect to: the home network (the private ranges 10/8, 172.16/12 and
/// 192.168/16, the shared addresses 100.64/10 of carriers and VPNs, the local IPv6 range fc00::/7) and the internet,
/// also other containers in the Docker network of WaveMP, since a media server may run there. Never the server itself
/// and the addresses of the system: loopback, unspecified, link-local (with the metadata service of cloud servers),
/// multicast, broadcast and reserved addresses (<see cref="NetworkAddressScope.Special"/>), the addresses of the
/// network interfaces of the server (the WaveMP container itself) and those of the database (the names in
/// <c>DB_HOST</c>), both read at the time of the check. IPv6 addresses that carry an IPv4 address are judged by that
/// address. Every connection resolves the name of the server, checks every address it resolves to and connects to
/// exactly those addresses, so a name that resolves to another address later is checked again; TLS still checks the
/// name of the server. No proxy and no redirect is used, so nothing goes around the check. A refused target fails like a
/// server that cannot be reached.
/// </summary>
/// <param name="resolve">Resolves a host name to its addresses (literal addresses as they are).</param>
/// <param name="ownAddresses">The addresses of the network interfaces of the server.</param>
/// <param name="databaseHosts">The host names of the database.</param>
/// <param name="connect">Opens a connection to one of the addresses at the port.</param>
internal sealed class MediaServerTargets(
    Func<string, CancellationToken, Task<IPAddress[]>> resolve,
    Func<IEnumerable<IPAddress>> ownAddresses,
    Func<IEnumerable<string>> databaseHosts,
    Func<IPAddress[], int, CancellationToken, ValueTask<Stream>> connect)
{
    /// <summary>
    /// The longest a connection to a media server may take to open, with the name resolution.
    /// </summary>
    public static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(10);

    /// <summary>
    /// The targets of the system: the resolver and the network interfaces of the server, and TCP connections.
    /// </summary>
    public static MediaServerTargets Of(Func<IEnumerable<string>> databaseHosts)
    {
        return new MediaServerTargets(Dns.GetHostAddressesAsync, InterfaceAddresses, databaseHosts, ConnectTcpAsync);
    }

    /// <summary>
    /// The host names of a host setting of the database such as <c>DB_HOST</c>: one or several hosts separated by
    /// commas, each optionally with its port (<c>db:5432</c>, <c>[fd00::5]:5432</c>); a folder of a Unix socket is no
    /// host.
    /// </summary>
    public static IReadOnlyList<string> HostsOf(string? setting)
    {
        List<string> hosts = [];
        foreach (string entry in (setting ?? string.Empty).Split(',', StringSplitOptions.TrimEntries))
        {
            string host = entry;
            if (host.StartsWith('['))
            {
                int end = host.IndexOf(']', StringComparison.Ordinal);
                host = end > 0 ? host[1..end] : host;
            }
            else if (host.Count(character => character == ':') == 1)
            {
                host = host[..host.IndexOf(':', StringComparison.Ordinal)];
            }

            if (host.Length > 0 && !host.StartsWith('/'))
            {
                hosts.Add(host);
            }
        }

        return hosts;
    }

    /// <summary>
    /// Whether the host of a base address may be entered at all: not a name of the server itself (<c>localhost</c>,
    /// also with a trailing dot or as a subdomain) and not a literal address that is never a target. Names and the
    /// addresses of the server and the database are checked when a connection opens.
    /// </summary>
    public static bool IsAllowedHost(Uri address)
    {
        ArgumentNullException.ThrowIfNull(address);
        string host = address.DnsSafeHost.TrimEnd('.');
        if (address.IsLoopback
            || host.Length == 0
            || host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return !IPAddress.TryParse(host, out IPAddress? literal)
            || NetworkAddresses.ScopeOf(literal) != NetworkAddressScope.Special;
    }

    /// <summary>
    /// The HTTP handler of the requests to media servers: every connection goes through <see cref="ConnectAsync"/>,
    /// without proxy, redirects, cookies or credentials of the system.
    /// </summary>
    public SocketsHttpHandler CreateHandler()
    {
        return new SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            ConnectTimeout = ConnectTimeout,
            AutomaticDecompression = DecompressionMethods.All,
            AllowAutoRedirect = false,
            UseCookies = false,
            UseProxy = false,
            Proxy = null,
            Credentials = null,
            ConnectCallback = (context, cancellationToken) => ConnectAsync(context.DnsEndPoint, cancellationToken),
        };
    }

    /// <summary>
    /// Opens a connection to the host and port if every address the host resolves to is allowed; otherwise, and if the
    /// name is unknown, fails with an <see cref="HttpRequestException"/> like a server that cannot be reached.
    /// </summary>
    public async ValueTask<Stream> ConnectAsync(DnsEndPoint endPoint, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(endPoint);
        IPAddress[] addresses;
        HashSet<IPAddress> refused;
        try
        {
            addresses = await resolve(endPoint.Host, cancellationToken);
            refused = await RefusedAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is SocketException or ArgumentException)
        {
            // An unknown name, or one the resolver refuses (e.g. the unspecified address), cannot be reached.
            throw new HttpRequestException(
                HttpRequestError.NameResolutionError,
                "The media server cannot be reached.",
                exception);
        }

        if (addresses.Length == 0 || !addresses.All(address => IsAllowed(address, refused)))
        {
            throw new HttpRequestException(HttpRequestError.ConnectionError, "The media server cannot be reached.");
        }

        return await connect(addresses, endPoint.Port, cancellationToken);
    }

    private static bool IsAllowed(IPAddress address, HashSet<IPAddress> refused)
    {
        return NetworkAddresses.ScopeOf(address) != NetworkAddressScope.Special
            && !refused.Contains(NetworkAddresses.Normalize(address));
    }

    /// <summary>
    /// The addresses of the server and of the database, as they are now.
    /// </summary>
    private async Task<HashSet<IPAddress>> RefusedAsync(CancellationToken cancellationToken)
    {
        HashSet<IPAddress> refused = [.. ownAddresses().Select(NetworkAddresses.Normalize)];
        foreach (string host in databaseHosts())
        {
            foreach (IPAddress address in await resolve(host, cancellationToken))
            {
                refused.Add(NetworkAddresses.Normalize(address));
            }
        }

        return refused;
    }

    private static IEnumerable<IPAddress> InterfaceAddresses()
    {
        return NetworkInterface.GetAllNetworkInterfaces()
            .SelectMany(networkInterface => networkInterface.GetIPProperties().UnicastAddresses)
            .Select(unicast => unicast.Address);
    }

    private static async ValueTask<Stream> ConnectTcpAsync(
        IPAddress[] addresses,
        int port,
        CancellationToken cancellationToken)
    {
        Socket socket = new(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(addresses, port, cancellationToken);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }
}
