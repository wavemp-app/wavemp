using System.Net.Http.Headers;
using System.Reflection;

namespace WaveMP.Core.StreamingServices.Http;

/// <summary>
/// What the HTTP clients of the streaming services share: the User-Agent and the time limit of a request.
/// </summary>
internal static class StreamingHttp
{
    /// <summary>
    /// The longest a single request to a service may take; a remote control that waits longer is of no use.
    /// </summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    /// <summary>
    /// The User-Agent of the requests, e.g. <c>WaveMP/1.0.42 (https://github.com/wavemp-app/wavemp)</c>.
    /// </summary>
    public static ProductInfoHeaderValue[] UserAgent { get; } =
    [
        new("WaveMP", ReadVersion()),
        new("(https://github.com/wavemp-app/wavemp)"),
    ];

    /// <summary>
    /// An HTTP client on the shared handler, with the User-Agent and the time limit.
    /// </summary>
    public static HttpClient Create(HttpMessageHandler handler)
    {
        HttpClient client = new(handler, disposeHandler: false) { Timeout = Timeout };
        foreach (ProductInfoHeaderValue product in UserAgent)
        {
            client.DefaultRequestHeaders.UserAgent.Add(product);
        }

        return client;
    }

    private static string ReadVersion()
    {
        string version = typeof(StreamingHttp).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "1.0.0";

        // The source revision after "+" is no part of the product version.
        int plus = version.IndexOf('+', StringComparison.Ordinal);
        return plus > 0 ? version[..plus] : version;
    }
}
