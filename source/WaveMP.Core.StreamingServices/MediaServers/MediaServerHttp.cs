using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using WaveMP.Core.StreamingServices.Http;

namespace WaveMP.Core.StreamingServices.MediaServers;

/// <summary>
/// The requests to media servers: GET with JSON, a time limit and a size limit of the answer. Redirects are not
/// followed, so the token or key never goes to another address than the one the user entered. Neither addresses with
/// their query nor answers are logged, since a Subsonic request carries its token in the query.
/// </summary>
internal sealed class MediaServerHttp(HttpClient http, ILogger<MediaServerHttp> logger)
{
    /// <summary>
    /// The longest a request may take, with reading the whole answer; a large playlist may take a while on a small
    /// server.
    /// </summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>
    /// The largest answer that is read, far above a page of songs.
    /// </summary>
    public const int MaxResponseBytes = 32 * 1024 * 1024;

    /// <summary>
    /// The longest wait of a 429 that is passed on; a longer one is shortened.
    /// </summary>
    private static readonly TimeSpan _longestWait = TimeSpan.FromMinutes(10);

    /// <summary>
    /// An HTTP client for media servers on the handler, with the User-Agent and the time limit.
    /// </summary>
    public static HttpClient CreateClient(HttpMessageHandler handler)
    {
        HttpClient client = StreamingHttp.Create(handler);
        client.Timeout = Timeout;
        client.MaxResponseContentBufferSize = MaxResponseBytes;
        return client;
    }

    /// <summary>
    /// Sends a GET to the address with the headers and reads the JSON of the answer.
    /// </summary>
    /// <param name="kind">The kind of the server, for the log.</param>
    /// <param name="url">The address with its query.</param>
    /// <param name="headers">The headers of the server, e.g. its token.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    public async Task<MediaServerResponse> GetAsync(
        MediaServerKind kind,
        Uri url,
        IReadOnlyDictionary<string, string> headers,
        CancellationToken cancellationToken)
    {
        using HttpRequestMessage request = new(HttpMethod.Get, url);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        foreach ((string name, string value) in headers)
        {
            request.Headers.TryAddWithoutValidation(name, value);
        }

        // The time limit of the client ends at the headers of the answer; this one also covers reading its body, so a
        // server that sends it slowly cannot keep the request open.
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(http.Timeout);
        try
        {
            using HttpResponseMessage response = await http.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                limit.Token);
            MediaServerOutcome outcome = OutcomeOf(response.StatusCode);
            if (outcome != MediaServerOutcome.Ok)
            {
                if (outcome == MediaServerOutcome.Unavailable)
                {
                    logger.LogWarning(
                        "The {Kind} server answered {Path} with {Status}",
                        kind,
                        url.AbsolutePath,
                        (int)response.StatusCode);
                }

                return new MediaServerResponse(
                    outcome,
                    MediaServerResponse.EmptyBody,
                    outcome == MediaServerOutcome.RateLimited ? RetryAfterOf(response) : null);
            }

            if (response.Content.Headers.ContentLength > MaxResponseBytes)
            {
                logger.LogWarning("The {Kind} server sent too large an answer for {Path}", kind, url.AbsolutePath);
                return MediaServerResponse.Of(MediaServerOutcome.Unavailable);
            }

            await using Stream stream = await response.Content.ReadAsStreamAsync(limit.Token);
            await using LimitedStream limited = new(stream, MaxResponseBytes);
            using JsonDocument document = await JsonDocument.ParseAsync(
                limited,
                cancellationToken: limit.Token);
            return new MediaServerResponse(MediaServerOutcome.Ok, document.RootElement.Clone());
        }
        catch (JsonException)
        {
            logger.LogWarning("The {Kind} server gave no JSON for {Path}", kind, url.AbsolutePath);
            return MediaServerResponse.Of(MediaServerOutcome.Unavailable);
        }
        catch (InvalidDataException)
        {
            logger.LogWarning("The {Kind} server sent too large an answer for {Path}", kind, url.AbsolutePath);
            return MediaServerResponse.Of(MediaServerOutcome.Unavailable);
        }
        catch (Exception exception) when (exception is HttpRequestException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            // The exception names the host at most, never the query with a token.
            logger.LogWarning(
                "The {Kind} server cannot be reached for {Path}: {Error}",
                kind,
                url.AbsolutePath,
                exception.GetType().Name);
            return MediaServerResponse.Of(MediaServerOutcome.Unavailable);
        }
    }

    private static MediaServerOutcome OutcomeOf(HttpStatusCode status)
    {
        return status switch
        {
            >= HttpStatusCode.OK and < HttpStatusCode.MultipleChoices => MediaServerOutcome.Ok,
            HttpStatusCode.Unauthorized => MediaServerOutcome.Unauthorized,
            HttpStatusCode.Forbidden => MediaServerOutcome.Forbidden,
            HttpStatusCode.NotFound => MediaServerOutcome.NotFound,
            HttpStatusCode.TooManyRequests => MediaServerOutcome.RateLimited,
            _ => MediaServerOutcome.Unavailable,
        };
    }

    private static TimeSpan? RetryAfterOf(HttpResponseMessage response)
    {
        TimeSpan? wait = response.Headers.RetryAfter?.Delta;
        return wait > _longestWait ? _longestWait : wait;
    }

    /// <summary>
    /// A stream that fails with <see cref="InvalidDataException"/> after more than the given number of bytes.
    /// </summary>
    private sealed class LimitedStream(Stream inner, long maxBytes) : Stream
    {
        private long _read;

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => _read;
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            return Count(inner.Read(buffer, offset, count));
        }

        public override async ValueTask<int> ReadAsync(
            Memory<byte> buffer,
            CancellationToken cancellationToken = default)
        {
            return Count(await inner.ReadAsync(buffer, cancellationToken));
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            return ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
        }

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            throw new NotSupportedException();
        }

        public override void SetLength(long value)
        {
            throw new NotSupportedException();
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            throw new NotSupportedException();
        }

        private int Count(int read)
        {
            _read += read;
            return _read > maxBytes
                ? throw new InvalidDataException("The answer of the media server is too large.")
                : read;
        }
    }
}
