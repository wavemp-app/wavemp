using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace WaveMP.Core.StreamingServices.YouTube;

internal sealed class YouTubeApiClient(HttpClient http, ILogger<YouTubeApiClient> logger) : IYouTubeApiClient
{
    /// <summary>
    /// The longest wait of a 429 that is passed on; a longer one is shortened.
    /// </summary>
    private static readonly TimeSpan _longestWait = TimeSpan.FromMinutes(10);

    /// <summary>
    /// The reasons of the YouTube Data API for a used up quota or too many requests.
    /// </summary>
    private static readonly HashSet<string> _quotaReasons = new(StringComparer.Ordinal)
    {
        "quotaExceeded",
        "rateLimitExceeded",
        "userRateLimitExceeded",
        "dailyLimitExceeded",
        "RATE_LIMIT_EXCEEDED",
    };

    /// <summary>
    /// The reasons for an API that is not enabled in the project.
    /// </summary>
    private static readonly HashSet<string> _notEnabledReasons = new(StringComparer.Ordinal)
    {
        "accessNotConfigured",
        "SERVICE_DISABLED",
    };

    public async Task<YouTubeApiResponse> GetAsync(
        string accessToken,
        string pathAndQuery,
        CancellationToken cancellationToken = default)
    {
        using HttpRequestMessage request = new(HttpMethod.Get, new Uri(YouTubeEndpoints.Api, pathAndQuery));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        try
        {
            using HttpResponseMessage response = await http.SendAsync(request, cancellationToken);
            JsonElement content = await ReadAsync(response, cancellationToken);
            YouTubeApiOutcome outcome = OutcomeOf(response.StatusCode, ReasonsOf(content));
            switch (outcome)
            {
                case YouTubeApiOutcome.Unavailable:
                    logger.LogWarning(
                        "YouTube answered {Path} with {Status}",
                        PathOf(pathAndQuery),
                        (int)response.StatusCode);
                    break;
                case YouTubeApiOutcome.NotEnabled:
                    logger.LogWarning(
                        "The YouTube Data API is not enabled in the Google Cloud project of the OAuth client");
                    break;
                case YouTubeApiOutcome.RateLimited:
                    logger.LogInformation("YouTube limits the requests of the project ({Path})", PathOf(pathAndQuery));
                    break;
                default:
                    break;
            }

            return new YouTubeApiResponse(
                outcome,
                outcome == YouTubeApiOutcome.Ok ? content : YouTubeApiResponse.EmptyBody,
                outcome == YouTubeApiOutcome.RateLimited ? RetryAfterOf(response) : null);
        }
        catch (Exception exception) when (exception is HttpRequestException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            logger.LogWarning(exception, "YouTube cannot be reached for {Path}", PathOf(pathAndQuery));
            return YouTubeApiResponse.Of(YouTubeApiOutcome.Unavailable);
        }
    }

    /// <summary>
    /// How an answer counts: the status code with the reasons the API gives for a 403.
    /// </summary>
    internal static YouTubeApiOutcome OutcomeOf(HttpStatusCode status, IReadOnlyCollection<string> reasons)
    {
        return status switch
        {
            >= HttpStatusCode.OK and < HttpStatusCode.MultipleChoices => YouTubeApiOutcome.Ok,
            HttpStatusCode.Unauthorized => YouTubeApiOutcome.Unauthorized,
            HttpStatusCode.Forbidden when reasons.Any(_quotaReasons.Contains) => YouTubeApiOutcome.RateLimited,
            HttpStatusCode.Forbidden when reasons.Any(_notEnabledReasons.Contains) => YouTubeApiOutcome.NotEnabled,
            HttpStatusCode.Forbidden => YouTubeApiOutcome.Forbidden,
            HttpStatusCode.NotFound => YouTubeApiOutcome.NotFound,
            HttpStatusCode.TooManyRequests => YouTubeApiOutcome.RateLimited,
            _ => YouTubeApiOutcome.Unavailable,
        };
    }

    /// <summary>
    /// The reasons of an error answer: <c>error.errors[].reason</c> and <c>error.details[].reason</c>.
    /// </summary>
    private static IReadOnlyCollection<string> ReasonsOf(JsonElement content)
    {
        List<string> reasons = [];
        if (content.ValueKind != JsonValueKind.Object
            || !content.TryGetProperty("error", out JsonElement error)
            || error.ValueKind != JsonValueKind.Object)
        {
            return reasons;
        }

        foreach (string list in new[] { "errors", "details" })
        {
            if (!error.TryGetProperty(list, out JsonElement items) || items.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            reasons.AddRange(items.EnumerateArray()
                .Where(item => item.ValueKind == JsonValueKind.Object)
                .Select(item => item.TryGetProperty("reason", out JsonElement reason)
                    && reason.ValueKind == JsonValueKind.String
                    ? reason.GetString()
                    : null)
                .OfType<string>());
        }

        return reasons;
    }

    private static TimeSpan? RetryAfterOf(HttpResponseMessage response)
    {
        RetryConditionHeaderValue? retryAfter = response.Headers.RetryAfter;
        TimeSpan? wait = retryAfter?.Delta;
        if (wait is null && retryAfter?.Date is { } date)
        {
            wait = date - DateTimeOffset.UtcNow;
        }

        return wait is not { } value
            ? null
            : value < TimeSpan.Zero ? TimeSpan.Zero : value > _longestWait ? _longestWait : value;
    }

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        string text = await response.Content.ReadAsStringAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(text))
        {
            return YouTubeApiResponse.EmptyBody;
        }

        try
        {
            using var document = JsonDocument.Parse(text);
            return document.RootElement.Clone();
        }
        catch (JsonException)
        {
            return YouTubeApiResponse.EmptyBody;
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
