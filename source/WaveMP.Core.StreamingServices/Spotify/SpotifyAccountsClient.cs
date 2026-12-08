using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using WaveMP.Data.Entities;

namespace WaveMP.Core.StreamingServices.Spotify;

internal sealed class SpotifyAccountsClient(
    HttpClient http,
    TimeProvider timeProvider,
    ILogger<SpotifyAccountsClient> logger) : ISpotifyAccountsClient
{
    public Task<SpotifyTokenResult> ExchangeCodeAsync(
        SpotifyApp app,
        string code,
        string redirectUri,
        CancellationToken cancellationToken = default)
    {
        return RequestAsync(
            app,
            [
                new("grant_type", "authorization_code"),
                new("code", code),
                new("redirect_uri", redirectUri),
            ],
            cancellationToken);
    }

    public Task<SpotifyTokenResult> RefreshAsync(
        SpotifyApp app,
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

    public async Task<ServiceKeyTestResult> CheckAppAsync(
        SpotifyApp app,
        CancellationToken cancellationToken = default)
    {
        SpotifyTokenResult result = await RequestAsync(
            app,
            [new("grant_type", "client_credentials")],
            cancellationToken);
        return result.Status switch
        {
            SpotifyTokenStatus.Issued => ServiceKeyTestResult.Working,
            SpotifyTokenStatus.Rejected => ServiceKeyTestResult.Rejected,
            _ => ServiceKeyTestResult.Unavailable,
        };
    }

    private async Task<SpotifyTokenResult> RequestAsync(
        SpotifyApp app,
        IReadOnlyList<KeyValuePair<string, string>> form,
        CancellationToken cancellationToken)
    {
        using HttpRequestMessage request = new(HttpMethod.Post, SpotifyEndpoints.Token);
        request.Headers.Authorization = new AuthenticationHeaderValue(
            "Basic",
            Convert.ToBase64String(Encoding.UTF8.GetBytes($"{app.ClientId}:{app.ClientSecret}")));
        request.Content = new FormUrlEncodedContent(form);
        try
        {
            using HttpResponseMessage response = await http.SendAsync(request, cancellationToken);
            if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized)
            {
                // invalid_grant (code or refresh token not valid) or invalid_client (wrong app); the details stay
                // out of the log, they may repeat the values.
                logger.LogInformation("Spotify rejected a token request ({Status})", (int)response.StatusCode);
                return SpotifyTokenResult.Rejected;
            }

            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Spotify answered a token request with {Status}", (int)response.StatusCode);
                return SpotifyTokenResult.Unavailable;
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
                logger.LogWarning("Spotify answered a token request without a token");
                return SpotifyTokenResult.Unavailable;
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
            return new SpotifyTokenResult(
                SpotifyTokenStatus.Issued,
                accessToken.GetString(),
                timeProvider.GetUtcNow().AddSeconds(seconds),
                refreshToken);
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            logger.LogWarning(exception, "Spotify cannot be reached for a token");
            return SpotifyTokenResult.Unavailable;
        }
    }
}
