using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Http.Headers;
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WaveMP.Core.Images.Encodings;
using WaveMP.Core.Images.Options;

namespace WaveMP.Core.Images.Downloads;

internal sealed class ImageDownloader(
    [FromKeyedServices(ImageDownloader.HandlerKey)] HttpMessageHandler handler,
    IImageNormalizer normalizer,
    IOptions<ImageDownloadOptions> options,
    ILogger<ImageDownloader> logger) : IImageDownloader
{
    /// <summary>
    /// The key of the <see cref="HttpMessageHandler"/> of the downloads (a keyed singleton), e.g. for tests that
    /// replace it with simulated web servers.
    /// </summary>
    public const string HandlerKey = Extensions.ServiceCollectionExtensions.ImageDownloadHandlerKey;

    /// <summary>
    /// Size of the test conversion that proves the content is a picture that can be decoded.
    /// </summary>
    internal const int CheckSize = 16;

    private const int BufferSize = 81_920;

    /// <summary>
    /// The User-Agent of the downloads, with the name, version and public address of the project as contact, e.g.
    /// <c>WaveMP/1.0.42 ( https://github.com/wavemp-app/wavemp )</c>, as the policies of services such as Wikimedia
    /// ask for; they refuse generic agents with 403.
    /// </summary>
    public static ProductInfoHeaderValue[] UserAgent { get; } =
    [
        new("WaveMP", Version()),
        new("( https://github.com/wavemp-app/wavemp )"),
    ];

    public async Task<ImageDownloadResult> DownloadAsync(
        string address,
        CancellationToken cancellationToken = default)
    {
        ImageDownloadOptions limits = options.Value;
        if (!TryParse(address, limits.AllowLocalNetwork, out Uri? url))
        {
            logger.LogDebug("A picture was not loaded: the address is no absolute http or https address");
            return ImageDownloadResult.Failed;
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(limits.Timeout);
        try
        {
            byte[]? content = await LoadAsync(url, limits, timeout.Token);
            if (content is null)
            {
                return ImageDownloadResult.Failed;
            }

            if (AcceptedImages.Detect(content) is not { } contentType)
            {
                logger.LogDebug("A picture was not loaded from {Host}: the content is no picture", url.Host);
                return ImageDownloadResult.Failed;
            }

            ImageNormalizeResult check = await normalizer.NormalizeAsync(content, CheckSize, false, timeout.Token);
            if (check.Status != ImageNormalizeStatus.Normalized)
            {
                logger.LogDebug("A picture was not loaded from {Host}: it cannot be decoded", url.Host);
                return ImageDownloadResult.Failed;
            }

            return new ImageDownloadResult(content, contentType);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogDebug(
                "A picture was not loaded from {Host}: it took longer than {Timeout}",
                url.Host,
                limits.Timeout);
            return ImageDownloadResult.Failed;
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException
            or InvalidOperationException)
        {
            logger.LogDebug(exception, "A picture was not loaded from {Host}", url.Host);
            return ImageDownloadResult.Failed;
        }
    }

    /// <summary>
    /// Whether the address is an absolute <c>http</c> or <c>https</c> address without user name or password that does
    /// not name the server itself or, unless <paramref name="allowLocalNetwork"/>, an address of the local network (see
    /// <see cref="ImageDownloadTargets"/>).
    /// </summary>
    internal static bool TryParse(
        string? address,
        bool allowLocalNetwork,
        [NotNullWhen(true)] out Uri? url)
    {
        url = null;
        if (string.IsNullOrWhiteSpace(address)
            || !Uri.TryCreate(address.Trim(), UriKind.Absolute, out Uri? parsed)
            || !IsWebAddress(parsed, allowLocalNetwork))
        {
            return false;
        }

        url = parsed;
        return true;
    }

    private static bool IsWebAddress(Uri url, bool allowLocalNetwork)
    {
        return (url.Scheme == Uri.UriSchemeHttp || url.Scheme == Uri.UriSchemeHttps)
            && !string.IsNullOrEmpty(url.Host)
            && string.IsNullOrEmpty(url.UserInfo)
            && ImageDownloadTargets.IsAllowedHost(url, allowLocalNetwork);
    }

    /// <summary>
    /// Follows at most the allowed redirects to a successful response and reads its body up to the size limit;
    /// <c>null</c> if that fails.
    /// </summary>
    private async Task<byte[]?> LoadAsync(Uri url, ImageDownloadOptions limits, CancellationToken cancellationToken)
    {
        using HttpClient client = new(handler, disposeHandler: false) { Timeout = Timeout.InfiniteTimeSpan };
        Uri current = url;
        for (int redirects = 0; ; redirects++)
        {
            using HttpRequestMessage request = new(HttpMethod.Get, current);
            foreach (ProductInfoHeaderValue product in UserAgent)
            {
                request.Headers.UserAgent.Add(product);
            }

            request.Headers.Accept.ParseAdd("image/jpeg, image/png, image/webp");
            using HttpResponseMessage response = await client.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);
            if (IsRedirect(response.StatusCode))
            {
                if (redirects >= limits.MaxRedirects
                    || response.Headers.Location is not { } location
                    || !Uri.TryCreate(current, location, out Uri? next)
                    || !IsWebAddress(next, limits.AllowLocalNetwork))
                {
                    logger.LogDebug("A picture was not loaded from {Host}: a redirect was refused", current.Host);
                    return null;
                }

                current = next;
                continue;
            }

            if (response.StatusCode != HttpStatusCode.OK)
            {
                logger.LogDebug(
                    "A picture was not loaded from {Host}: status {Status}",
                    current.Host,
                    (int)response.StatusCode);
                return null;
            }

            if (response.Content.Headers.ContentLength > limits.MaxBytes)
            {
                logger.LogDebug("A picture was not loaded from {Host}: it is too large", current.Host);
                return null;
            }

            return await ReadLimitedAsync(response.Content, limits.MaxBytes, current, cancellationToken);
        }
    }

    private async Task<byte[]?> ReadLimitedAsync(
        HttpContent content,
        long maxBytes,
        Uri url,
        CancellationToken cancellationToken)
    {
        await using Stream body = await content.ReadAsStreamAsync(cancellationToken);
        using MemoryStream copy = new();
        byte[] buffer = new byte[BufferSize];
        int read;
        while ((read = await body.ReadAsync(buffer, cancellationToken)) > 0)
        {
            if (copy.Length + read > maxBytes)
            {
                logger.LogDebug("A picture was not loaded from {Host}: it is too large", url.Host);
                return null;
            }

            copy.Write(buffer, 0, read);
        }

        return copy.ToArray();
    }

    private static string Version()
    {
        string version = typeof(ImageDownloader).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "1.0.0";

        // The source revision after "+" is no part of the product version.
        int plus = version.IndexOf('+', StringComparison.Ordinal);
        return plus > 0 ? version[..plus] : version;
    }

    private static bool IsRedirect(HttpStatusCode status)
    {
        return status is HttpStatusCode.MovedPermanently
            or HttpStatusCode.Found
            or HttpStatusCode.SeeOther
            or HttpStatusCode.TemporaryRedirect
            or HttpStatusCode.PermanentRedirect;
    }
}
