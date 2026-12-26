using WaveMP.Data.Entities;

namespace WaveMP.Core.StreamingServices.YouTube;

/// <summary>
/// The OAuth 2.0 endpoints of Google: tokens for the Google account of a profile, with the OAuth client of the server.
/// Never throws for network errors; the result says what happened.
/// </summary>
public interface IYouTubeAccountsClient
{
    /// <summary>
    /// Trades the code of an authorization for an access and a refresh token (authorization code flow with PKCE:
    /// <paramref name="codeVerifier"/> is the verifier of the challenge of the authorization).
    /// </summary>
    Task<YouTubeTokenResult> ExchangeCodeAsync(
        YouTubeApp app,
        string code,
        string redirectUri,
        string codeVerifier,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets a new access token with the refresh token.
    /// </summary>
    Task<YouTubeTokenResult> RefreshAsync(
        YouTubeApp app,
        string refreshToken,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Revokes a refresh token at Google, so the access of WaveMP disappears from the Google account as well. Best
    /// effort: returns whether Google confirmed it.
    /// </summary>
    Task<bool> RevokeAsync(string token, CancellationToken cancellationToken = default);

    /// <summary>
    /// Checks the client ID and secret without an account and without changing anything: Google authenticates the
    /// client before it looks at the code, so a code that cannot be valid is refused as <c>invalid_grant</c> for a
    /// valid client and as <c>invalid_client</c> for a wrong ID or secret.
    /// </summary>
    Task<ServiceKeyTestResult> CheckAppAsync(YouTubeApp app, CancellationToken cancellationToken = default);
}
