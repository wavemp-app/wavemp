using Microsoft.Extensions.Logging;
using WaveMP.Core.StreamingServices.Authorizations;
using WaveMP.Core.StreamingServices.Results;
using WaveMP.Core.StreamingServices.YouTube.Models;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.StreamingServices.YouTube;

internal sealed class YouTubeConnectionService(
    IStreamingConnectionRepository connections,
    YouTubeAccess access,
    YouTubeAuthorizationStates states,
    IYouTubeAccountsClient accounts,
    IYouTubeApiClient api,
    IYouTubeCredentialProtector protector,
    IYouTubeLibrary library,
    TimeProvider timeProvider,
    ILogger<YouTubeConnectionService> logger) : IYouTubeConnectionService
{
    /// <summary>
    /// The request for the channel of the account, also the check that the read access was allowed.
    /// </summary>
    private const string AccountRequest = "channels?part=snippet,contentDetails&mine=true";

    public async Task<YouTubeConnectionState> GetStateAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        if (await access.GetAppAsync(cancellationToken) is not { } app)
        {
            return new YouTubeConnectionState(YouTubeConnectionStatus.NotConfigured);
        }

        StreamingConnection? connection = await connections.FindAsync(
            userId,
            StreamingService.YouTube,
            cancellationToken);
        YouTubeConnectionState state = StateOf(connection);

        // A connection of another client than the server has now no longer works, even before it is used.
        return state.Status == YouTubeConnectionStatus.Connected
            && protector.Unprotect(connection!.ProtectedCredential)?.ClientId != app.ClientId
            ? state with { Status = YouTubeConnectionStatus.AuthorizationFailed }
            : state;
    }

    public async Task<StreamingResult<YouTubeAuthorization>> CreateAuthorizationAsync(
        Guid userId,
        string redirectUri,
        CancellationToken cancellationToken = default)
    {
        if (await access.GetAppAsync(cancellationToken) is not { } app)
        {
            return StreamingResult<YouTubeAuthorization>.Failed(StreamingStatus.NotConfigured);
        }

        if (ReturnAddresses.Of(redirectUri, YouTubeEndpoints.ReturnPath) is not { } returnAddress)
        {
            return StreamingResult<YouTubeAuthorization>.Failed(StreamingStatus.InvalidReturnAddress);
        }

        YouTubeAuthorizationStart start = states.Create(userId, returnAddress);
        string query = string.Join(
            '&',
            new Dictionary<string, string>
            {
                ["response_type"] = "code",
                ["client_id"] = app.ClientId,
                ["scope"] = YouTubeEndpoints.Scope,
                ["redirect_uri"] = returnAddress,
                ["state"] = start.State,
                ["code_challenge"] = start.CodeChallenge,
                ["code_challenge_method"] = PkceCodes.Method,

                // A refresh token, also when the account allowed WaveMP before.
                ["access_type"] = "offline",
                ["prompt"] = "consent",
            }.Select(entry => $"{entry.Key}={Uri.EscapeDataString(entry.Value)}"));
        UriBuilder url = new(YouTubeEndpoints.Authorize) { Query = query };
        return StreamingResult<YouTubeAuthorization>.Done(new YouTubeAuthorization(url.Uri, states.ExpiresAt()));
    }

    public async Task<YouTubeConnectResult> ConnectAsync(
        Guid userId,
        string code,
        string state,
        CancellationToken cancellationToken = default)
    {
        if (states.Take(userId, state) is not { } answer)
        {
            return new YouTubeConnectResult(YouTubeConnectStatus.InvalidState);
        }

        if (await access.GetAppAsync(cancellationToken) is not { } app)
        {
            return new YouTubeConnectResult(YouTubeConnectStatus.NotConfigured);
        }

        YouTubeTokenResult token = await accounts.ExchangeCodeAsync(
            app,
            code,
            answer.RedirectUri,
            answer.CodeVerifier,
            cancellationToken);
        if (token.Status == YouTubeTokenStatus.Rejected)
        {
            return new YouTubeConnectResult(YouTubeConnectStatus.Rejected);
        }

        if (token is not { Status: YouTubeTokenStatus.Issued, AccessToken: { } accessToken, RefreshToken: { } refresh })
        {
            return new YouTubeConnectResult(YouTubeConnectStatus.Unavailable);
        }

        // Also the check that the user allowed the read access: without it the API refuses with 403.
        YouTubeApiResponse channel = await api.GetAsync(accessToken, AccountRequest, cancellationToken);
        if (channel.Outcome != YouTubeApiOutcome.Ok || YouTubeJson.ReadAccount(channel.Body) is not { } account)
        {
            logger.LogWarning("YouTube did not tell the channel of a new connection ({Outcome})", channel.Outcome);
            return new YouTubeConnectResult(
                channel.Outcome is YouTubeApiOutcome.Unauthorized or YouTubeApiOutcome.Forbidden
                    ? YouTubeConnectStatus.Rejected
                    : YouTubeConnectStatus.Unavailable);
        }

        access.Forget(userId);
        StreamingConnection? replaced = await connections.FindAsync(
            userId,
            StreamingService.YouTube,
            cancellationToken);
        StreamingConnection saved = await connections.SaveAsync(
            new StreamingConnection
            {
                Id = Guid.CreateVersion7(),
                UserId = userId,
                Service = StreamingService.YouTube,
                AccountName = Shorten(account.Name),
                Premium = false,
                ProtectedCredential = protector.Protect(new YouTubeCredential(app.ClientId, refresh)),
                Status = StreamingConnectionStatus.Active,
                ConnectedAt = timeProvider.GetUtcNow(),
            },
            cancellationToken);
        access.Keep(saved, accessToken, token.ExpiresAt);
        logger.LogInformation("YouTube connected for profile {UserId}", userId);
        if (replaced is not null && protector.Unprotect(replaced.ProtectedCredential) is { } old
            && old.RefreshToken != refresh)
        {
            await RevokeReplacedAsync(app, old, account, cancellationToken);
        }

        return new YouTubeConnectResult(YouTubeConnectStatus.Connected, StateOf(saved));
    }

    /// <summary>
    /// Revokes the refresh token of the connection a new one replaced, best effort, so the old access disappears from
    /// its Google account. Google revokes the whole grant of a token, so a token of the same client and the same
    /// account is left alone: revoking it would end the new connection as well. A token of another client is always
    /// revoked; one of the same client only if it still works and belongs to another channel. Without a channel the
    /// accounts cannot be told apart, so nothing is revoked then.
    /// </summary>
    private async Task RevokeReplacedAsync(
        YouTubeApp app,
        YouTubeCredential old,
        YouTubeAccount account,
        CancellationToken cancellationToken)
    {
        if (old.ClientId == app.ClientId)
        {
            if (account.ChannelId is null)
            {
                return;
            }

            YouTubeTokenResult refreshed = await accounts.RefreshAsync(app, old.RefreshToken, cancellationToken);
            if (refreshed is not { Status: YouTubeTokenStatus.Issued, AccessToken: { } oldAccess })
            {
                // Google no longer accepts it (or cannot be reached): nothing to revoke, or nothing known.
                return;
            }

            YouTubeApiResponse channel = await api.GetAsync(oldAccess, AccountRequest, cancellationToken);
            if (channel.Outcome != YouTubeApiOutcome.Ok
                || YouTubeJson.ReadAccount(channel.Body)?.ChannelId is not { } oldChannel
                || oldChannel == account.ChannelId)
            {
                return;
            }
        }

        await accounts.RevokeAsync(old.RefreshToken, cancellationToken);
    }

    public async Task<bool> DisconnectAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        access.Forget(userId);
        StreamingConnection? connection = await connections.FindAsync(
            userId,
            StreamingService.YouTube,
            cancellationToken);
        if (connection is null)
        {
            return false;
        }

        bool removed = await connections.DeleteAsync(userId, StreamingService.YouTube, cancellationToken);
        if (protector.Unprotect(connection.ProtectedCredential) is { } credential)
        {
            // The access also disappears from the Google account; if Google cannot be reached, the user removes it
            // in the account settings.
            await accounts.RevokeAsync(credential.RefreshToken, cancellationToken);
        }

        if (removed)
        {
            logger.LogInformation("YouTube disconnected for profile {UserId}", userId);
        }

        return removed;
    }

    public async Task<StreamingResult<YouTubeConnectionState>> TestAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        StreamingResult<YouTubeAccount> account = await library.GetAccountAsync(userId, cancellationToken);
        StreamingConnection? connection = await connections.FindAsync(
            userId,
            StreamingService.YouTube,
            cancellationToken);
        switch (account.Status)
        {
            case StreamingStatus.Done when account.Value is { } found && connection is not null:
                await connections.SetAccountAsync(connection.Id, Shorten(found.Name), false, cancellationToken);
                return StreamingResult<YouTubeConnectionState>.Done(await GetStateAsync(userId, cancellationToken));
            case StreamingStatus.AuthorizationFailed:
                return StreamingResult<YouTubeConnectionState>.Done(await GetStateAsync(userId, cancellationToken));
            case StreamingStatus.NotConnected:
                return StreamingResult<YouTubeConnectionState>.Failed(StreamingStatus.NotConnected);
            default:
                return account.As<YouTubeConnectionState>();
        }
    }

    private static YouTubeConnectionState StateOf(StreamingConnection? connection)
    {
        return connection is null
            ? new YouTubeConnectionState(YouTubeConnectionStatus.NotConnected)
            : new YouTubeConnectionState(
                connection.Status == StreamingConnectionStatus.Active
                    ? YouTubeConnectionStatus.Connected
                    : YouTubeConnectionStatus.AuthorizationFailed,
                connection.AccountName,
                connection.ConnectedAt);
    }

    private static string Shorten(string name)
    {
        // The column takes 512 characters; channel names are far shorter.
        return name.Length <= 512 ? name : name[..512];
    }
}
