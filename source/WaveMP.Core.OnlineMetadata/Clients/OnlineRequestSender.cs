using System.Net;
using System.Net.Http.Headers;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WaveMP.Core.OnlineMetadata.Options;
using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Settings.Snapshots;

namespace WaveMP.Core.OnlineMetadata.Clients;

/// <summary>
/// Sends the requests to the online services: GET, or POST with a form (<see cref="OnlineRequest.Form"/>). Every
/// request depends on a switch (<see cref="OnlineGate"/>) that is checked immediately before every request that leaves,
/// so nothing is sent while the feature is off. Requests to MusicBrainz wait in the
/// <see cref="MusicBrainzRequestQueue"/>, requests of a <see cref="OnlineLane"/> are sent one after the other, and a
/// busy service (429 or 503) is asked again after a growing wait or the one it names (Retry-After), as long as that
/// wait is not longer than <see cref="OnlineMetadataOptions.MaxRetryDelay"/>. If it is, or the service stays busy, the
/// answer is <see cref="OnlineStatus.RateLimited"/> with the rest of the wait
/// (<see cref="OnlineResponse{T}.RetryAfter"/>) and its host is not asked again before the wait has passed (see
/// <see cref="OnlineRateLimits"/>). The request carries the User-Agent of <see cref="OnlineUserAgent"/>; requests of a
/// lane with a rate limit start at least <see cref="OnlineLanes.Interval"/> apart. Requests of the artist picture
/// lookup, of the genre lookup and of key tests use a client of their own that never follows redirects on its own: up
/// to <see cref="MaxRedirects"/> redirects are followed here, and only to addresses of the
/// <see cref="OnlineHostAllowlist"/>. Never throws for network errors; the answer says what happened. Logs name the
/// host only, never the address or a header.
/// </summary>
internal sealed class OnlineRequestSender(
    HttpClient http,
    HttpClient artistHttp,
    MusicBrainzRequestQueue queue,
    ISettingsSnapshot<OnlineMetadataSettings> settings,
    ISettingsSnapshot<ArtistPictureSettings> artistSettings,
    IOptions<OnlineMetadataOptions> options,
    IOptions<ArtistLookupClientOptions> artistOptions,
    TimeProvider timeProvider,
    ILogger<OnlineRequestSender> logger)
{
    /// <summary>
    /// Most redirects one request of the artist picture lookup follows.
    /// </summary>
    internal const int MaxRedirects = 3;

    private readonly SemaphoreSlim[] _lanes = [.. Enum.GetValues<OnlineLane>().Select(_ => new SemaphoreSlim(1, 1))];

    // The start of the last request of each lane, guarded by the semaphore of the lane.
    private readonly DateTimeOffset?[] _laneStarts = new DateTimeOffset?[Enum.GetValues<OnlineLane>().Length];

    private readonly OnlineRateLimits _rateLimits = new(timeProvider);

    /// <summary>
    /// The content of the answer to a GET request of the online search for album info, at most
    /// <paramref name="maxBytes"/> long.
    /// </summary>
    /// <param name="url">The address of the request.</param>
    /// <param name="queued">Whether the request waits for its turn in the queue of MusicBrainz.</param>
    /// <param name="maxBytes">Largest content that is read; larger answers count as unavailable.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    public Task<OnlineResponse<byte[]>> GetAsync(
        Uri url,
        bool queued,
        long maxBytes,
        CancellationToken cancellationToken)
    {
        return SendAsync(
            new OnlineRequest(url, OnlineGate.AlbumSearch, maxBytes) { Queued = queued },
            cancellationToken);
    }

    /// <summary>
    /// The content of the answer to the request.
    /// </summary>
    public async Task<OnlineResponse<byte[]>> SendAsync(OnlineRequest request, CancellationToken cancellationToken)
    {
        if (!IsOpen(request.Gate))
        {
            return OnlineResponse<byte[]>.Failed(OnlineStatus.Disabled);
        }

        SemaphoreSlim? lane = request.Lane is { } named ? _lanes[(int)named] : null;
        if (lane is null)
        {
            return await SendInLaneAsync(request, cancellationToken);
        }

        await lane.WaitAsync(cancellationToken);
        try
        {
            return await SendInLaneAsync(request, cancellationToken);
        }
        finally
        {
            lane.Release();
        }
    }

    /// <summary>
    /// The wait after the attempt <paramref name="attempt"/> (1 for the first): the one the service names, otherwise
    /// <paramref name="baseDelay"/> doubled with every attempt; never longer than <paramref name="maxDelay"/>.
    /// </summary>
    internal static TimeSpan RetryDelay(int attempt, TimeSpan? retryAfter, TimeSpan baseDelay, TimeSpan maxDelay)
    {
        TimeSpan wait = retryAfter is { } named && named > TimeSpan.Zero
            ? named
            : baseDelay * Math.Pow(2, Math.Max(0, attempt - 1));
        return wait > maxDelay ? maxDelay : wait;
    }

    /// <summary>
    /// Waits until the lane of the request may send again (see <see cref="OnlineLanes.Interval"/>) and notes the start;
    /// the caller holds the lane, so requests of a lane never start closer together.
    /// </summary>
    private async Task PaceAsync(OnlineRequest request, CancellationToken cancellationToken)
    {
        if (request.Lane is not { } lane)
        {
            return;
        }

        TimeSpan interval = OnlineLanes.Interval(lane);
        if (interval <= TimeSpan.Zero)
        {
            return;
        }

        TimeSpan wait = MusicBrainzRequestQueue.WaitTime(_laneStarts[(int)lane], timeProvider.GetUtcNow(), interval);
        if (wait > TimeSpan.Zero)
        {
            await Task.Delay(wait, timeProvider, cancellationToken);
        }

        _laneStarts[(int)lane] = timeProvider.GetUtcNow();
    }

    private bool IsOpen(OnlineGate gate)
    {
        return gate switch
        {
            OnlineGate.AlbumSearch => settings.Current.Enabled,
            OnlineGate.ArtistPictures => artistSettings.Current.OnlineLookupEnabled,
            OnlineGate.KeyTest => true,
            OnlineGate.GenreLookup => settings.Current.GenreLookupEnabled,
            _ => false,
        };
    }

    private async Task<OnlineResponse<byte[]>> SendInLaneAsync(
        OnlineRequest request,
        CancellationToken cancellationToken)
    {
        // Tests of API keys and the lookup of genres follow the stricter rules of the artist picture lookup.
        bool artist = request.Gate is OnlineGate.ArtistPictures or OnlineGate.KeyTest or OnlineGate.GenreLookup;
        OnlineMetadataOptions current = options.Value;
        int attempts = Math.Max(1, current.MaxAttempts);
        Uri url = request.Url;
        int redirects = 0;
        for (int attempt = 1; ; attempt++)
        {
            Exchange exchange;
            do
            {
                // Checked before every request that leaves, also after a wait or a redirect.
                if (!IsOpen(request.Gate))
                {
                    return OnlineResponse<byte[]>.Failed(OnlineStatus.Disabled);
                }

                if (artist && !OnlineHostAllowlist.IsAllowed(url, settings.Current.MusicBrainzUrl))
                {
                    logger.LogWarning(
                        "Refused a request of the {Gate} to {Host}: not an allowed https address",
                        request.Gate,
                        url.Host);
                    return OnlineResponse<byte[]>.Failed(OnlineStatus.Unavailable);
                }

                if (_rateLimits.Remaining(url) is { } remaining)
                {
                    logger.LogInformation(
                        "{Host} limits the requests; no request is sent to it for another {Remaining}",
                        url.Host,
                        remaining);
                    return OnlineResponse<byte[]>.RateLimited(remaining);
                }

                await PaceAsync(request, cancellationToken);
                exchange = await ExchangeAsync(request, url, artist, cancellationToken);
                if (exchange.Redirect is { } next)
                {
                    if (++redirects > MaxRedirects)
                    {
                        logger.LogWarning("{Host} redirected the request too often", url.Host);
                        return OnlineResponse<byte[]>.Failed(OnlineStatus.Unavailable);
                    }

                    url = next;
                }
            }
            while (exchange.Redirect is not null);

            if (exchange.Response is { } done)
            {
                if (done.Status is OnlineStatus.Found or OnlineStatus.NotFound)
                {
                    _rateLimits.Clear(url);
                }

                return done;
            }

            // Asking again before the named time would ignore the service and prolong the limit.
            if (attempt >= attempts || exchange.RetryAfter > current.MaxRetryDelay)
            {
                if (!exchange.IsLimit)
                {
                    logger.LogWarning("{Host} answered 503 {Attempts} times; giving up", url.Host, attempt);
                    return OnlineResponse<byte[]>.Failed(OnlineStatus.Unavailable);
                }

                TimeSpan blocked = _rateLimits.Block(
                    url,
                    exchange.RetryAfter,
                    current.RateLimitWait,
                    current.MaxRateLimitWait);
                logger.LogWarning(
                    "{Host} limits the requests ({StatusCode}, Retry-After {RetryAfter}); no request is sent to it "
                    + "for {Blocked}",
                    url.Host,
                    (int)exchange.Busy!,
                    exchange.RetryAfter,
                    blocked);
                return OnlineResponse<byte[]>.RateLimited(blocked);
            }

            TimeSpan wait = RetryDelay(attempt, exchange.RetryAfter, current.RetryDelay, current.MaxRetryDelay);
            if (wait < request.MinRetryDelay)
            {
                wait = request.MinRetryDelay;
            }

            logger.LogInformation("{Host} is busy; trying again in {Wait}", url.Host, wait);
            await Task.Delay(wait, timeProvider, cancellationToken);
        }
    }

    /// <summary>
    /// Sends one request: the final answer, a redirect to follow or a busy service.
    /// </summary>
    private async Task<Exchange> ExchangeAsync(
        OnlineRequest request,
        Uri url,
        bool artist,
        CancellationToken cancellationToken)
    {
        using CancellationTokenSource? timeout = artist
            ? CancellationTokenSource.CreateLinkedTokenSource(cancellationToken)
            : null;
        timeout?.CancelAfter(artistOptions.Value.RequestTimeout);
        CancellationToken token = timeout?.Token ?? cancellationToken;
        try
        {
            using HttpRequestMessage message = Message(request, url);
            using HttpResponseMessage response = await SendAsync(
                artist ? artistHttp : http,
                message,
                request.Queued,
                token);
            if (artist && IsRedirect(response.StatusCode))
            {
                if (request.Form is not null)
                {
                    // The fields of a form (e.g. an API key) go to the address of the request only.
                    logger.LogWarning("{Host} redirected a request with a form; it is not followed", url.Host);
                    return Exchange.Done(OnlineStatus.Unavailable);
                }

                if (response.Headers.Location is not { } location)
                {
                    logger.LogWarning("{Host} redirected the request without a target", url.Host);
                    return Exchange.Done(OnlineStatus.Unavailable);
                }

                return new Exchange(null, new Uri(url, location), null);
            }

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return Exchange.Done(OnlineStatus.NotFound);
            }

            if (request.Gate == OnlineGate.KeyTest
                && response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                logger.LogInformation("{Host} refused the API key of the test", url.Host);
                return Exchange.Done(OnlineStatus.Rejected);
            }

            if (request.ReadsErrorAnswers && response.StatusCode == HttpStatusCode.BadRequest)
            {
                // The service names the reason in the content; the client reads it.
                return new Exchange(
                    await ReadContentAsync(url, response, request.MaxBytes, token, cancellationToken),
                    null,
                    null);
            }

            if (IsBusy(response.StatusCode))
            {
                TimeSpan? retryAfter = RetryAfter(response);

                // MusicBrainz limits with 503; other services mean an outage by 503 unless they name a wait.
                bool limit = response.StatusCode == HttpStatusCode.TooManyRequests
                    || request.Queued
                    || retryAfter is not null;
                return new Exchange(null, null, retryAfter) { Busy = response.StatusCode, IsLimit = limit };
            }

            return new Exchange(await ReadAsync(url, response, request.MaxBytes, token, cancellationToken), null, null);
        }
        catch (HttpRequestException exception)
        {
            logger.LogWarning("{Host} cannot be reached: {Reason}", url.Host, exception.Message);
            return Exchange.Done(OnlineStatus.Unavailable);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("{Host} did not answer in time", url.Host);
            return Exchange.Done(OnlineStatus.Unavailable);
        }
    }

    /// <summary>
    /// The request message; the further headers only go to the host of the original address.
    /// </summary>
    private static HttpRequestMessage Message(OnlineRequest request, Uri url)
    {
        HttpRequestMessage message = request.Form is { } form
            ? new HttpRequestMessage(HttpMethod.Post, url) { Content = new FormUrlEncodedContent(form) }
            : new HttpRequestMessage(HttpMethod.Get, url);
        foreach (ProductInfoHeaderValue product in OnlineUserAgent.Products)
        {
            message.Headers.UserAgent.Add(product);
        }

        if (string.Equals(url.IdnHost, request.Url.IdnHost, StringComparison.OrdinalIgnoreCase))
        {
            foreach ((string name, string value) in request.Headers)
            {
                message.Headers.TryAddWithoutValidation(name, value);
            }
        }

        return message;
    }

    private static bool IsRedirect(HttpStatusCode status)
    {
        return status is HttpStatusCode.MovedPermanently or HttpStatusCode.Found or HttpStatusCode.SeeOther
            or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect;
    }

    private static bool IsBusy(HttpStatusCode status)
    {
        return status is HttpStatusCode.ServiceUnavailable or HttpStatusCode.TooManyRequests;
    }

    /// <summary>
    /// Sends <paramref name="request"/> and returns once the headers of the answer are there; a queued request holds
    /// its turn in the queue of MusicBrainz until then, so requests start strictly one after the other.
    /// </summary>
    private async Task<HttpResponseMessage> SendAsync(
        HttpClient client,
        HttpRequestMessage request,
        bool queued,
        CancellationToken cancellationToken)
    {
        if (!queued)
        {
            return await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        }

        using IDisposable turn = await queue.EnterAsync(cancellationToken);
        return await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
    }

    private async Task<OnlineResponse<byte[]>> ReadAsync(
        Uri url,
        HttpResponseMessage response,
        long maxBytes,
        CancellationToken readToken,
        CancellationToken cancellationToken)
    {
        if (!response.IsSuccessStatusCode)
        {
            if (response.StatusCode == HttpStatusCode.Forbidden)
            {
                // Services such as Wikimedia answer 403 to clients that do not follow their policy for bots.
                logger.LogWarning("{Host} refused the request (403)", url.Host);
            }
            else
            {
                logger.LogWarning("{Host} answered {StatusCode}", url.Host, (int)response.StatusCode);
            }

            return OnlineResponse<byte[]>.Failed(OnlineStatus.Unavailable);
        }

        return await ReadContentAsync(url, response, maxBytes, readToken, cancellationToken);
    }

    /// <summary>
    /// The content of an answer, at most <paramref name="maxBytes"/> long.
    /// </summary>
    private async Task<OnlineResponse<byte[]>> ReadContentAsync(
        Uri url,
        HttpResponseMessage response,
        long maxBytes,
        CancellationToken readToken,
        CancellationToken cancellationToken)
    {
        if (response.Content.Headers.ContentLength > maxBytes)
        {
            logger.LogWarning("The answer of {Host} is larger than {MaxBytes} bytes", url.Host, maxBytes);
            return OnlineResponse<byte[]>.Failed(OnlineStatus.Unavailable);
        }

        try
        {
            await using Stream stream = await response.Content.ReadAsStreamAsync(readToken);
            using MemoryStream content = new();
            byte[] buffer = new byte[81920];
            int read;
            while ((read = await stream.ReadAsync(buffer, readToken)) > 0)
            {
                if (content.Length + read > maxBytes)
                {
                    logger.LogWarning("The answer of {Host} is larger than {MaxBytes} bytes", url.Host, maxBytes);
                    return OnlineResponse<byte[]>.Failed(OnlineStatus.Unavailable);
                }

                content.Write(buffer, 0, read);
            }

            return OnlineResponse<byte[]>.Found(content.ToArray());
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            logger.LogWarning("The answer of {Host} broke off: {Reason}", url.Host, exception.Message);
            return OnlineResponse<byte[]>.Failed(OnlineStatus.Unavailable);
        }
    }

    private TimeSpan? RetryAfter(HttpResponseMessage response)
    {
        RetryConditionHeaderValue? retryAfter = response.Headers.RetryAfter;
        if (retryAfter?.Delta is { } delta)
        {
            return delta;
        }

        return retryAfter?.Date is { } date ? date - timeProvider.GetUtcNow() : null;
    }

    /// <summary>
    /// Outcome of one request: the final answer, the target of a redirect, or a busy service with the wait it named.
    /// </summary>
    private sealed record Exchange(OnlineResponse<byte[]>? Response, Uri? Redirect, TimeSpan? RetryAfter)
    {
        /// <summary>
        /// The status of a busy service (429 or 503).
        /// </summary>
        public HttpStatusCode? Busy { get; init; }

        /// <summary>
        /// Whether the busy answer limits the requests (429, 503 of MusicBrainz or with Retry-After) rather than
        /// telling of an outage.
        /// </summary>
        public bool IsLimit { get; init; }

        public static Exchange Done(OnlineStatus status)
        {
            return new Exchange(OnlineResponse<byte[]>.Failed(status), null, null);
        }
    }
}
