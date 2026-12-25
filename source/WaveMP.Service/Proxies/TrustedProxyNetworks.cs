using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Sockets;

namespace WaveMP.Service.Proxies;

/// <summary>
/// Reads the trusted proxies of <see cref="ReverseProxyOptions.TrustedProxies"/>: IPv4 and IPv6 addresses, each a
/// network of its own, and networks in CIDR notation such as <c>172.18.0.0/16</c>.
/// </summary>
public static class TrustedProxyNetworks
{
    public const string InvalidMessage =
        "ReverseProxy:TrustedProxies must list IP addresses or networks such as 172.18.0.0/16, separated by commas.";

    private static readonly char[] _separators = [',', ';', ' ', '\t', '\r', '\n'];

    /// <summary>
    /// The networks of the list; <c>false</c> if an entry is no address and no network. An empty list has none.
    /// </summary>
    public static bool TryParse(string? value, [NotNullWhen(true)] out IReadOnlyList<IPNetwork>? networks)
    {
        networks = null;
        List<IPNetwork> parsed = [];
        foreach (string entry in (value ?? string.Empty).Split(_separators, StringSplitOptions.RemoveEmptyEntries))
        {
            if (entry.Contains('/', StringComparison.Ordinal))
            {
                if (!IPNetwork.TryParse(entry, out IPNetwork network))
                {
                    return false;
                }

                parsed.Add(network);
                continue;
            }

            // IPAddress also reads forms such as "10" (0.0.0.10); a proxy is named by a full address.
            bool isFullAddress = entry.Contains(':', StringComparison.Ordinal) || entry.Count(c => c == '.') == 3;
            if (!isFullAddress || !IPAddress.TryParse(entry, out IPAddress? address))
            {
                return false;
            }

            parsed.Add(new IPNetwork(address, address.AddressFamily == AddressFamily.InterNetwork ? 32 : 128));
        }

        networks = parsed;
        return true;
    }
}
