using WaveMP.Data.Entities;

namespace WaveMP.Core.StreamingServices.Spotify;

/// <summary>
/// The accounts service of Spotify: tokens for the account of a profile, with the developer app of the profile. Never
/// throws for network errors; the result says what happened.
/// </summary>
public interface ISpotifyAccountsClient
{
    /// <summary>
    /// Trades the code of an authorization for an access and a refresh token (authorization code flow).
    /// </summary>
    Task<SpotifyTokenResult> ExchangeCodeAsync(
        SpotifyApp app,
        string code,
        string redirectUri,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets a new access token with the refresh token; Spotify may issue a new refresh token with it.
    /// </summary>
    Task<SpotifyTokenResult> RefreshAsync(
        SpotifyApp app,
        string refreshToken,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Checks the client ID and secret of the app with a token of the app itself (client credentials flow), which
    /// changes nothing and needs no account.
    /// </summary>
    Task<ServiceKeyTestResult> CheckAppAsync(SpotifyApp app, CancellationToken cancellationToken = default);
}
