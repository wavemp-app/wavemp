using System.Net;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Options;

namespace WaveMP.Service.Proxies;

/// <summary>
/// Logs a warning, once per start, when a request names a client in <c>X-Forwarded-For</c> but does not come from a
/// trusted proxy (<see cref="ReverseProxyOptions.TrustedProxies"/>): behind a reverse proxy that is not trusted, every
/// client has the address of the proxy, so e.g. the limit of wrong API keys of one client applies to all of them. The
/// warning names the address of the proxy as the server sees it, which is the address to trust. Runs before the
/// forwarded headers are applied.
/// </summary>
public sealed class UntrustedProxyWarningMiddleware(
    RequestDelegate next,
    IOptions<ForwardedHeadersOptions> options,
    ILogger<UntrustedProxyWarningMiddleware> logger)
{
    private int _warned;

    public Task InvokeAsync(HttpContext context)
    {
        if (Volatile.Read(ref _warned) == 0
            && context.Request.Headers.ContainsKey(ForwardedHeadersDefaults.XForwardedForHeaderName)
            && context.Connection.RemoteIpAddress is { } address
            && !IsTrusted(options.Value, address)
            && Interlocked.Exchange(ref _warned, 1) == 0)
        {
            logger.LogWarning(
                "A request with X-Forwarded-For came from {Address}, which is no trusted proxy, so its clients count as "
                    + "this address. If WaveMP runs behind a reverse proxy at this address, set "
                    + "ReverseProxy__TrustedProxies to it",
                address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address);
        }

        return next(context);
    }

    /// <summary>
    /// Whether the forwarded headers of a request from the address are applied, as the middleware of the forwarded
    /// headers decides it.
    /// </summary>
    internal static bool IsTrusted(ForwardedHeadersOptions options, IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6 && IsTrusted(options, address.MapToIPv4()))
        {
            return true;
        }

        return options.KnownProxies.Contains(address)
            || options.KnownIPNetworks.Any(network => network.Contains(address));
    }
}
