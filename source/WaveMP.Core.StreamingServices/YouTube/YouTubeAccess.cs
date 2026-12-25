using Microsoft.Extensions.Logging;
using WaveMP.Core.ServiceKeys.Definitions;
using WaveMP.Core.ServiceKeys.Services;
using WaveMP.Core.ServiceKeys.Values;
using WaveMP.Core.StreamingServices.Results;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.StreamingServices.YouTube;

/// <summary>
/// Access to the Google account of a profile: the OAuth client of the server and a valid access token, refreshed from
/// the stored refresh token when needed. A refresh token Google refuses, or one of another client than the server has
/// now, marks the connection as failed; the profile connects again then.
/// </summary>
public sealed class YouTubeAccess(
    IStreamingConnectionRepository connections,
    IServiceKeyProvider serviceKeys,
    IYouTubeCredentialProtector protector,
    IYouTubeAccountsClient accounts,
    YouTubeTokenCache cache,
    TimeProvider timeProvider,
    ILogger<YouTubeAccess> logger)
{
    /// <summary>
    /// The OAuth client of the server, or <c>null</c> if the admin has not entered one (or the stored keys cannot be
    /// read).
    /// </summary>
    public async Task<YouTubeApp?> GetAppAsync(CancellationToken cancellationToken = default)
    {
        ServiceKeyValues? values = await serviceKeys.GetAsync(ExternalService.YouTube, cancellationToken);
        return values?[ServiceKeyField.ClientId] is { } clientId && values[ServiceKeyField.ClientSecret] is { } secret
            ? new YouTubeApp(clientId, secret)
            : null;
    }

    /// <summary>
    /// A valid access token of the account of the profile.
    /// </summary>
    /// <param name="userId">The profile.</param>
    /// <param name="refresh">Gets a new token even if one is kept, e.g. after YouTube refused the kept one.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    public async Task<StreamingResult<string>> GetAccessTokenAsync(
        Guid userId,
        bool refresh = false,
        CancellationToken cancellationToken = default)
    {
        if (await GetAppAsync(cancellationToken) is not { } app)
        {
            return StreamingResult<string>.Failed(StreamingStatus.NotConfigured);
        }

        StreamingConnection? connection = await connections.FindAsync(
            userId,
            StreamingService.YouTube,
            cancellationToken);
        if (connection is null)
        {
            return StreamingResult<string>.Failed(StreamingStatus.NotConnected);
        }

        if (connection.Status == StreamingConnectionStatus.AuthorizationFailed)
        {
            return StreamingResult<string>.Failed(StreamingStatus.AuthorizationFailed);
        }

        YouTubeCredential? credential = protector.Unprotect(connection.ProtectedCredential);
        if (credential is null || credential.ClientId != app.ClientId)
        {
            // Unreadable, or issued to another client than the server has now: only a new connection helps.
            logger.LogInformation(
                "The YouTube connection of profile {UserId} does not fit the client of the server; it has to connect "
                    + "again",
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

            YouTubeTokenResult token = await accounts.RefreshAsync(app, credential.RefreshToken, cancellationToken);
            switch (token.Status)
            {
                case YouTubeTokenStatus.Issued when token.AccessToken is { } accessToken:
                    cache.Store(userId, key, accessToken, token.ExpiresAt);
                    if (token.RefreshToken is { } newRefreshToken && newRefreshToken != credential.RefreshToken)
                    {
                        await connections.SetCredentialAsync(
                            connection.Id,
                            protector.Protect(credential with { RefreshToken = newRefreshToken }),
                            cancellationToken);
                    }

                    return StreamingResult<string>.Done(accessToken);
                case YouTubeTokenStatus.Rejected:
                    logger.LogInformation(
                        "Google refused the connection of profile {UserId}; it has to connect again",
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
    /// Marks the connection of the profile as failed after YouTube refused a fresh access token.
    /// </summary>
    public async Task FailAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        if (await connections.FindAsync(userId, StreamingService.YouTube, cancellationToken) is { } connection)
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
