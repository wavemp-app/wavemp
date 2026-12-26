using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using WaveMP.Data.Entities;

namespace WaveMP.Core.StreamingServices.YouTube;

internal sealed class YouTubeAccountsClient(
    HttpClient http,
    TimeProvider timeProvider,
    ILogger<YouTubeAccountsClient> logger) : IYouTubeAccountsClient
{
    /// <summary>
    /// The code and redirect address of the test of a client; Google never issued such a code.
    /// </summary>
    private const string TestCode = "wavemp-test-of-the-client";

    private const string TestRedirectUri = "https://localhost/wavemp-test-of-the-client";

    public Task<YouTubeTokenResult> ExchangeCodeAsync(
        YouTubeApp app,
        string code,
        string redirectUri,
        string codeVerifier,
        CancellationToken cancellationToken = default)
    {
        return RequestAsync(
            app,
            [
                new("grant_type", "authorization_code"),
                new("code", code),
                new("redirect_uri", redirectUri),
                new("code_verifier", codeVerifier),
            ],
            cancellationToken);
    }

    public Task<YouTubeTokenResult> RefreshAsync(
        YouTubeApp app,
        string refreshToken,
        CancellationToken cancellationToken = default)
    {
        return RequestAsync(
            app,
            [
                new("grant_type", "refresh_token"),
                new("refresh_token", refreshToken),
            ],
            cancellationToken);
    }

    public async Task<bool> RevokeAsync(string token, CancellationToken cancellationToken = default)
    {
        using HttpRequestMessage request = new(HttpMethod.Post, YouTubeEndpoints.Revoke)
        {
            Content = new FormUrlEncodedContent([new KeyValuePair<string, string>("token", token)]),
        };
        try
        {
            using HttpResponseMessage response = await http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogInformation("Google did not revoke a token ({Status})", (int)response.StatusCode);
            }

            return response.IsSuccessStatusCode;
        }
        catch (Exception exception) when (exception is HttpRequestException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            logger.LogWarning(exception, "Google cannot be reached to revoke a token");
            return false;
        }
    }

    public async Task<ServiceKeyTestResult> CheckAppAsync(
        YouTubeApp app,
        CancellationToken cancellationToken = default)
    {
        (HttpStatusCode? status, string? error) = await SendAsync(
            app,
            [
                new("grant_type", "authorization_code"),
                new("code", TestCode),
                new("redirect_uri", TestRedirectUri),
            ],
            cancellationToken);
        return CheckResultOf(status, error);
    }

    /// <summary>
    /// What the answer to the test of a client says about the client.
    /// </summary>
    internal static ServiceKeyTestResult CheckResultOf(HttpStatusCode? status, string? error)
    {
        return (status, error) switch
        {
            // The client was accepted; only the code (or its redirect address) was not.
            (HttpStatusCode.BadRequest, "invalid_grant" or "redirect_uri_mismatch") => ServiceKeyTestResult.Working,
            (HttpStatusCode.Unauthorized, _) => ServiceKeyTestResult.Rejected,
            (_, "invalid_client" or "unauthorized_client" or "deleted_client") => ServiceKeyTestResult.Rejected,
            _ => ServiceKeyTestResult.Unavailable,
        };
    }

    private async Task<YouTubeTokenResult> RequestAsync(
        YouTubeApp app,
        IReadOnlyList<KeyValuePair<string, string>> form,
        CancellationToken cancellationToken)
    {
        using HttpRequestMessage request = RequestOf(app, form);
        try
        {
            using HttpResponseMessage response = await http.SendAsync(request, cancellationToken);
            if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized)
            {
                // invalid_grant (code or refresh token not valid) or invalid_client (wrong client); the details stay
                // out of the log, they may repeat the values.
                logger.LogInformation("Google rejected a token request ({Status})", (int)response.StatusCode);
                return YouTubeTokenResult.Rejected;
            }

            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Google answered a token request with {Status}", (int)response.StatusCode);
                return YouTubeTokenResult.Unavailable;
            }

            using JsonDocument document = await JsonDocument.ParseAsync(
                await response.Content.ReadAsStreamAsync(cancellationToken),
                cancellationToken: cancellationToken);
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("access_token", out JsonElement accessToken)
                || accessToken.ValueKind != JsonValueKind.String
                || string.IsNullOrEmpty(accessToken.GetString()))
            {
                logger.LogWarning("Google answered a token request without a token");
                return YouTubeTokenResult.Unavailable;
            }

            int seconds = root.TryGetProperty("expires_in", out JsonElement expires)
                && expires.ValueKind == JsonValueKind.Number
                && expires.TryGetInt32(out int value)
                ? Math.Clamp(value, 60, 86_400)
                : 3600;
            string? refreshToken = root.TryGetProperty("refresh_token", out JsonElement refresh)
                && refresh.ValueKind == JsonValueKind.String
                && refresh.GetString() is { Length: > 0 } token
                ? token
                : null;
            return new YouTubeTokenResult(
                YouTubeTokenStatus.Issued,
                accessToken.GetString(),
                timeProvider.GetUtcNow().AddSeconds(seconds),
                refreshToken);
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            logger.LogWarning(exception, "Google cannot be reached for a token");
            return YouTubeTokenResult.Unavailable;
        }
    }

    /// <summary>
    /// Sends a token request and returns the status and the <c>error</c> of the answer, or no status if Google cannot
    /// be reached.
    /// </summary>
    private async Task<(HttpStatusCode? Status, string? Error)> SendAsync(
        YouTubeApp app,
        IReadOnlyList<KeyValuePair<string, string>> form,
        CancellationToken cancellationToken)
    {
        using HttpRequestMessage request = RequestOf(app, form);
        try
        {
            using HttpResponseMessage response = await http.SendAsync(request, cancellationToken);
            string? error = null;
            string text = await response.Content.ReadAsStringAsync(cancellationToken);
            try
            {
                using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(text) ? "{}" : text);
                error = document.RootElement.ValueKind == JsonValueKind.Object
                    && document.RootElement.TryGetProperty("error", out JsonElement value)
                    && value.ValueKind == JsonValueKind.String
                    ? value.GetString()
                    : null;
            }
            catch (JsonException)
            {
                // No JSON: only the status counts.
            }

            return (response.StatusCode, error);
        }
        catch (Exception exception) when (exception is HttpRequestException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            logger.LogWarning(exception, "Google cannot be reached to test a client");
            return (null, null);
        }
    }

    private static HttpRequestMessage RequestOf(YouTubeApp app, IReadOnlyList<KeyValuePair<string, string>> form)
    {
        // Google takes the client in the body (client_secret_post), as its guide for web server apps shows.
        return new HttpRequestMessage(HttpMethod.Post, YouTubeEndpoints.Token)
        {
            Content = new FormUrlEncodedContent(
            [
                .. form,
                new KeyValuePair<string, string>("client_id", app.ClientId),
                new KeyValuePair<string, string>("client_secret", app.ClientSecret),
            ]),
        };
    }
}
