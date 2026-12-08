using Microsoft.Extensions.Logging;
using WaveMP.Core.ServiceKeys.Definitions;
using WaveMP.Core.ServiceKeys.Services;
using WaveMP.Core.ServiceKeys.Values;
using WaveMP.Core.StreamingServices.Results;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.StreamingServices.Spotify;

/// <summary>
/// Access to the Spotify account of a profile: its developer app and a valid access token, refreshed from the stored
/// refresh token when needed. A refresh token Spotify refuses, or one of another app than the profile has now, marks
/// the connection as failed; the profile connects again then.
/// </summary>
public sealed class SpotifyAccess(
    IStreamingConnectionRepository connections,
    IServiceKeyProvider serviceKeys,
    ISpotifyCredentialProtector protector,
    ISpotifyAccountsClient accounts,
    SpotifyTokenCache cache,
    TimeProvider timeProvider,
    ILogger<SpotifyAccess> logger)
{
    /// <summary>
    /// The developer app of the profile, or <c>null</c> if it has none (or the stored keys cannot be read).
    /// </summary>
    public async Task<SpotifyApp?> GetAppAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        ServiceKeyValues? values = await serviceKeys.GetForProfileAsync(
            userId,
            ExternalService.Spotify,
            cancellationToken);
        return values?[ServiceKeyField.ClientId] is { } clientId && values[ServiceKeyField.ClientSecret] is { } secret
            ? new SpotifyApp(clientId, secret)
            : null;
    }

    /// <summary>
    /// A valid access token of the account of the profile.
    /// </summary>
    /// <param name="userId">The profile.</param>
    /// <param name="refresh">Gets a new token even if one is kept, e.g. after Spotify refused the kept one.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    public async Task<StreamingResult<string>> GetAccessTokenAsync(
        Guid userId,
        bool refresh = false,
        CancellationToken cancellationToken = default)
    {
        if (await GetAppAsync(userId, cancellationToken) is not { } app)
        {
            return StreamingResult<string>.Failed(StreamingStatus.NotConfigured);
        }

        StreamingConnection? connection = await connections.FindAsync(
            userId,
            StreamingService.Spotify,
            cancellationToken);
        if (connection is null)
        {
            return StreamingResult<string>.Failed(StreamingStatus.NotConnected);
        }

        if (connection.Status == StreamingConnectionStatus.AuthorizationFailed)
        {
            return StreamingResult<string>.Failed(StreamingStatus.AuthorizationFailed);
        }

        SpotifyCredential? credential = protector.Unprotect(connection.ProtectedCredential);
        if (credential is null || credential.ClientId != app.ClientId)
        {
            // Unreadable, or issued to another app than the profile has now: only a new connection helps.
            logger.LogInformation(
                "The Spotify connection of profile {UserId} does not fit its app; it has to connect again",
                userId);
            await FailAsync(connection, cancellationToken);
            return StreamingResult<string>.Failed(StreamingStatus.AuthorizationFailed);
        }

        string key = KeyOf(connection);
        if (!refresh && cache.Find(userId, key, timeProvider.GetUtcNow()) is { } kept)
        {
            return StreamingResult<string>.Done(kept);
        }

        SemaphoreSlim gate = cache.LockOf(userId);
        await gate.WaitAsync(cancellationToken);
        try
        {
            // Another request may have refreshed while this one waited.
            if (!refresh && cache.Find(userId, key, timeProvider.GetUtcNow()) is { } refreshed)
            {
                return StreamingResult<string>.Done(refreshed);
            }

            SpotifyTokenResult token = await accounts.RefreshAsync(app, credential.RefreshToken, cancellationToken);
            switch (token.Status)
            {
                case SpotifyTokenStatus.Issued when token.AccessToken is { } accessToken:
                    cache.Store(userId, key, accessToken, token.ExpiresAt);
                    if (token.RefreshToken is { } newRefreshToken && newRefreshToken != credential.RefreshToken)
                    {
                        await connections.SetCredentialAsync(
                            connection.Id,
                            protector.Protect(credential with { RefreshToken = newRefreshToken }),
                            cancellationToken);
                    }

                    return StreamingResult<string>.Done(accessToken);
                case SpotifyTokenStatus.Rejected:
                    logger.LogInformation(
                        "Spotify refused the connection of profile {UserId}; it has to connect again",
                        userId);
                    await FailAsync(connection, cancellationToken);
                    return StreamingResult<string>.Failed(StreamingStatus.AuthorizationFailed);
                default:
                    return StreamingResult<string>.Failed(StreamingStatus.Unavailable);
            }
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>
    /// Marks the connection of the profile as failed after Spotify refused a fresh access token.
    /// </summary>
    public async Task FailAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        if (await connections.FindAsync(userId, StreamingService.Spotify, cancellationToken) is { } connection)
        {
            await FailAsync(connection, cancellationToken);
        }
    }

    /// <summary>
    /// Keeps the access token of a new connection, so its first requests need no refresh.
    /// </summary>
    public void Keep(StreamingConnection connection, string accessToken, DateTimeOffset expiresAt)
    {
        cache.Store(connection.UserId, KeyOf(connection), accessToken, expiresAt);
    }

    /// <summary>
    /// Forgets the access token of the profile.
    /// </summary>
    public void Forget(Guid userId)
    {
        cache.Forget(userId);
    }

    private async Task FailAsync(StreamingConnection connection, CancellationToken cancellationToken)
    {
        cache.Forget(connection.UserId);
        await connections.SetStatusAsync(
            connection.Id,
            StreamingConnectionStatus.AuthorizationFailed,
            cancellationToken);
    }

    private static string KeyOf(StreamingConnection connection)
    {
        // Milliseconds: the database keeps the time to the microsecond, the saved object to the tick.
        return $"{connection.Id:N}:{connection.ConnectedAt.ToUnixTimeMilliseconds()}";
    }
}
