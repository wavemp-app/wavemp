using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace WaveMP.Core.StreamingServices.AppleMusic;

internal sealed class AppleMusicApiClient(HttpClient http, ILogger<AppleMusicApiClient> logger) : IAppleMusicApiClient
{
    /// <summary>
    /// The header of the Music User Token, as Apple names it.
    /// </summary>
    public const string MusicUserTokenHeader = "Music-User-Token";

    /// <summary>
    /// The longest wait of a 429 that is passed on; a longer one is shortened, the client asks again later anyway.
    /// </summary>
    private static readonly TimeSpan _longestWait = TimeSpan.FromMinutes(10);

    public async Task<AppleMusicApiResponse> GetAsync(
        string developerToken,
        string musicUserToken,
        string pathAndQuery,
        CancellationToken cancellationToken = default)
    {
        using HttpRequestMessage request = new(HttpMethod.Get, new Uri(AppleMusicEndpoints.Api, pathAndQuery));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", developerToken);
        request.Headers.TryAddWithoutValidation(MusicUserTokenHeader, musicUserToken);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        try
        {
            using HttpResponseMessage response = await http.SendAsync(request, cancellationToken);
            AppleMusicApiOutcome outcome = OutcomeOf(response.StatusCode);
            if (outcome != AppleMusicApiOutcome.Ok)
            {
                logger.LogInformation(
                    "Apple Music answered GET {Path} with {Status}",
                    PathOf(pathAndQuery),
                    (int)response.StatusCode);
                return new AppleMusicApiResponse(
                    outcome,
                    AppleMusicApiResponse.EmptyBody,
                    outcome == AppleMusicApiOutcome.RateLimited ? RetryAfterOf(response) : null);
            }

            return await ReadAsync(response, cancellationToken) is { } body
                ? new AppleMusicApiResponse(AppleMusicApiOutcome.Ok, body)
                : AppleMusicApiResponse.Of(AppleMusicApiOutcome.Unavailable);
        }
        catch (Exception exception) when (exception is HttpRequestException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            logger.LogWarning(exception, "Apple Music cannot be reached for GET {Path}", PathOf(pathAndQuery));
            return AppleMusicApiResponse.Of(AppleMusicApiOutcome.Unavailable);
        }
    }

    internal static AppleMusicApiOutcome OutcomeOf(HttpStatusCode status)
    {
        return status switch
        {
            >= HttpStatusCode.OK and < HttpStatusCode.MultipleChoices => AppleMusicApiOutcome.Ok,
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => AppleMusicApiOutcome.Unauthorized,
            HttpStatusCode.NotFound => AppleMusicApiOutcome.NotFound,
            HttpStatusCode.TooManyRequests => AppleMusicApiOutcome.RateLimited,
            _ => AppleMusicApiOutcome.Unavailable,
        };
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

    private static async Task<JsonElement?> ReadAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        string text = await response.Content.ReadAsStringAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(text))
        {
            return AppleMusicApiResponse.EmptyBody;
        }

        try
        {
            using var document = JsonDocument.Parse(text);
            return document.RootElement.Clone();
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// The path without the query, for the log.
    /// </summary>
    private static string PathOf(string pathAndQuery)
    {
        int query = pathAndQuery.IndexOf('?', StringComparison.Ordinal);
        return query < 0 ? pathAndQuery : pathAndQuery[..query];
    }
}
