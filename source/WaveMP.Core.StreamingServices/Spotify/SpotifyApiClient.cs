using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace WaveMP.Core.StreamingServices.Spotify;

internal sealed class SpotifyApiClient(HttpClient http, ILogger<SpotifyApiClient> logger) : ISpotifyApiClient
{
    /// <summary>
    /// The longest wait of a 429 that is passed on; a longer one is shortened, the client asks again later anyway.
    /// </summary>
    private static readonly TimeSpan _longestWait = TimeSpan.FromMinutes(10);

    public async Task<SpotifyApiResponse> SendAsync(
        string accessToken,
        HttpMethod method,
        string pathAndQuery,
        object? body = null,
        CancellationToken cancellationToken = default)
    {
        using HttpRequestMessage request = new(method, new Uri(SpotifyEndpoints.Api, pathAndQuery));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        if (body is not null)
        {
            request.Content = JsonContent.Create(body, body.GetType());
        }

        try
        {
            using HttpResponseMessage response = await http.SendAsync(request, cancellationToken);
            JsonElement content = await ReadAsync(response, cancellationToken);
            SpotifyApiOutcome outcome = OutcomeOf(response.StatusCode, SpotifyJson.ReadErrorReason(content));
            if (outcome == SpotifyApiOutcome.Unavailable)
            {
                logger.LogWarning(
                    "Spotify answered {Method} {Path} with {Status}",
                    method,
                    PathOf(pathAndQuery),
                    (int)response.StatusCode);
            }

            return new SpotifyApiResponse(
                outcome,
                outcome == SpotifyApiOutcome.Ok ? content : SpotifyApiResponse.EmptyBody,
                outcome == SpotifyApiOutcome.RateLimited ? RetryAfterOf(response) : null);
        }
        catch (Exception exception) when (exception is HttpRequestException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            logger.LogWarning(exception, "Spotify cannot be reached for {Method} {Path}", method, PathOf(pathAndQuery));
            return SpotifyApiResponse.Of(SpotifyApiOutcome.Unavailable);
        }
    }

    /// <summary>
    /// How an answer counts: the status code with the reason Spotify gives for 403 and 404.
    /// </summary>
    internal static SpotifyApiOutcome OutcomeOf(HttpStatusCode status, string? reason)
    {
        return status switch
        {
            >= HttpStatusCode.OK and < HttpStatusCode.MultipleChoices => SpotifyApiOutcome.Ok,
            HttpStatusCode.Unauthorized => SpotifyApiOutcome.Unauthorized,
            HttpStatusCode.Forbidden when reason == "PREMIUM_REQUIRED" => SpotifyApiOutcome.PremiumRequired,
            HttpStatusCode.Forbidden => SpotifyApiOutcome.Forbidden,
            HttpStatusCode.NotFound when reason == "NO_ACTIVE_DEVICE" => SpotifyApiOutcome.NoActiveDevice,
            HttpStatusCode.NotFound => SpotifyApiOutcome.NotFound,
            HttpStatusCode.TooManyRequests => SpotifyApiOutcome.RateLimited,
            _ => SpotifyApiOutcome.Unavailable,
        };
    }

    private TimeSpan? RetryAfterOf(HttpResponseMessage response)
    {
        RetryConditionHeaderValue? retryAfter = response.Headers.RetryAfter;
        TimeSpan? wait = retryAfter?.Delta;
        if (wait is null && retryAfter?.Date is { } date)
        {
            wait = date - DateTimeOffset.UtcNow;
        }

        if (wait is not { } value)
        {
            return null;
        }

        logger.LogInformation("Spotify limits the requests for {Seconds} s", (int)value.TotalSeconds);
        return value < TimeSpan.Zero ? TimeSpan.Zero : value > _longestWait ? _longestWait : value;
    }

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.StatusCode == HttpStatusCode.NoContent || response.Content.Headers.ContentLength == 0)
        {
            return SpotifyApiResponse.EmptyBody;
        }

        string text = await response.Content.ReadAsStringAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(text))
        {
            return SpotifyApiResponse.EmptyBody;
        }

        try
        {
            using var document = JsonDocument.Parse(text);
            return document.RootElement.Clone();
        }
        catch (JsonException)
        {
            // Some commands answer with plain text; only the status code counts then.
            return SpotifyApiResponse.EmptyBody;
        }
    }

    /// <summary>
    /// The path without the query, for the log: the query may name items of the account.
    /// </summary>
    private static string PathOf(string pathAndQuery)
    {
        int query = pathAndQuery.IndexOf('?', StringComparison.Ordinal);
        return query < 0 ? pathAndQuery : pathAndQuery[..query];
    }
}
