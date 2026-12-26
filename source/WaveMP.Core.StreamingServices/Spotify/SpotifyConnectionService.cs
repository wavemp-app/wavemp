using Microsoft.Extensions.Logging;
using WaveMP.Core.StreamingServices.Authorizations;
using WaveMP.Core.StreamingServices.Results;
using WaveMP.Core.StreamingServices.Spotify.Models;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.StreamingServices.Spotify;

internal sealed class SpotifyConnectionService(
    IStreamingConnectionRepository connections,
    SpotifyAccess access,
    SpotifyAuthorizationStates states,
    ISpotifyAccountsClient accounts,
    ISpotifyApiClient api,
    ISpotifyCredentialProtector protector,
    ISpotifyRemote remote,
    TimeProvider timeProvider,
    ILogger<SpotifyConnectionService> logger) : ISpotifyConnectionService
{
    public async Task<SpotifyConnectionState> GetStateAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        if (await access.GetAppAsync(userId, cancellationToken) is not { } app)
        {
            return new SpotifyConnectionState(SpotifyConnectionStatus.NotConfigured);
        }

        StreamingConnection? connection = await connections.FindAsync(
            userId,
            StreamingService.Spotify,
            cancellationToken);
        SpotifyConnectionState state = StateOf(connection);

        // A connection of another app than the profile has now no longer works, even before it is used.
        return state.Status == SpotifyConnectionStatus.Connected
            && protector.Unprotect(connection!.ProtectedCredential)?.ClientId != app.ClientId
            ? state with { Status = SpotifyConnectionStatus.AuthorizationFailed }
            : state;
    }

    public async Task<StreamingResult<SpotifyAuthorization>> CreateAuthorizationAsync(
        Guid userId,
        string redirectUri,
        CancellationToken cancellationToken = default)
    {
        if (await access.GetAppAsync(userId, cancellationToken) is not { } app)
        {
            return StreamingResult<SpotifyAuthorization>.Failed(StreamingStatus.NotConfigured);
        }

        if (ReturnAddresses.Of(redirectUri, SpotifyEndpoints.ReturnPath) is not { } returnAddress)
        {
            return StreamingResult<SpotifyAuthorization>.Failed(StreamingStatus.InvalidReturnAddress);
        }

        string query = string.Join(
            '&',
            new Dictionary<string, string>
            {
                ["response_type"] = "code",
                ["client_id"] = app.ClientId,
                ["scope"] = string.Join(' ', SpotifyEndpoints.Scopes),
                ["redirect_uri"] = returnAddress,
                ["state"] = states.Create(userId, returnAddress),
            }.Select(entry => $"{entry.Key}={Uri.EscapeDataString(entry.Value)}"));
        UriBuilder url = new(SpotifyEndpoints.Authorize) { Query = query };
        return StreamingResult<SpotifyAuthorization>.Done(new SpotifyAuthorization(url.Uri, states.ExpiresAt()));
    }

    public async Task<SpotifyConnectResult> ConnectAsync(
        Guid userId,
        string code,
        string state,
        CancellationToken cancellationToken = default)
    {
        if (states.Take(userId, state) is not { } redirectUri)
        {
            return new SpotifyConnectResult(SpotifyConnectStatus.InvalidState);
        }

        if (await access.GetAppAsync(userId, cancellationToken) is not { } app)
        {
            return new SpotifyConnectResult(SpotifyConnectStatus.NotConfigured);
        }

        SpotifyTokenResult token = await accounts.ExchangeCodeAsync(app, code, redirectUri, cancellationToken);
        if (token.Status == SpotifyTokenStatus.Rejected)
        {
            return new SpotifyConnectResult(SpotifyConnectStatus.Rejected);
        }

        if (token is not { Status: SpotifyTokenStatus.Issued, AccessToken: { } accessToken, RefreshToken: { } refresh })
        {
            return new SpotifyConnectResult(SpotifyConnectStatus.Unavailable);
        }

        SpotifyApiResponse me = await api.SendAsync(accessToken, HttpMethod.Get, "me", null, cancellationToken);
        if (me.Outcome != SpotifyApiOutcome.Ok || SpotifyJson.ReadAccount(me.Body) is not { } account)
        {
            logger.LogWarning("Spotify did not tell the account of a new connection ({Outcome})", me.Outcome);
            return new SpotifyConnectResult(
                me.Outcome is SpotifyApiOutcome.Unauthorized or SpotifyApiOutcome.Forbidden
                    ? SpotifyConnectStatus.Rejected
                    : SpotifyConnectStatus.Unavailable);
        }

        access.Forget(userId);
        StreamingConnection saved = await connections.SaveAsync(
            new StreamingConnection
            {
                Id = Guid.CreateVersion7(),
                UserId = userId,
                Service = StreamingService.Spotify,
                AccountName = Shorten(account.Name),
                Premium = account.Premium,
                ProtectedCredential = protector.Protect(new SpotifyCredential(app.ClientId, refresh)),
                Status = StreamingConnectionStatus.Active,
                ConnectedAt = timeProvider.GetUtcNow(),
            },
            cancellationToken);
        access.Keep(saved, accessToken, token.ExpiresAt);
        logger.LogInformation("Spotify connected for profile {UserId}", userId);
        return new SpotifyConnectResult(SpotifyConnectStatus.Connected, StateOf(saved));
    }

    public async Task<bool> DisconnectAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        access.Forget(userId);
        bool removed = await connections.DeleteAsync(userId, StreamingService.Spotify, cancellationToken);
        if (removed)
        {
            logger.LogInformation("Spotify disconnected for profile {UserId}", userId);
        }

        return removed;
    }

    public async Task<StreamingResult<SpotifyConnectionState>> TestAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        StreamingResult<SpotifyAccount> account = await remote.GetAccountAsync(userId, cancellationToken);
        StreamingConnection? connection = await connections.FindAsync(
            userId,
            StreamingService.Spotify,
            cancellationToken);
        switch (account.Status)
        {
            case StreamingStatus.Done when account.Value is { } found && connection is not null:
                await connections.SetAccountAsync(
                    connection.Id,
                    Shorten(found.Name),
                    found.Premium,
                    cancellationToken);
                return StreamingResult<SpotifyConnectionState>.Done(
                    await GetStateAsync(userId, cancellationToken));
            case StreamingStatus.NotConfigured:
            case StreamingStatus.AuthorizationFailed:
                return StreamingResult<SpotifyConnectionState>.Done(await GetStateAsync(userId, cancellationToken));
            case StreamingStatus.NotConnected:
                return StreamingResult<SpotifyConnectionState>.Failed(StreamingStatus.NotConnected);
            default:
                return account.As<SpotifyConnectionState>();
        }
    }

    private static SpotifyConnectionState StateOf(StreamingConnection? connection)
    {
        return connection is null
            ? new SpotifyConnectionState(SpotifyConnectionStatus.NotConnected)
            : new SpotifyConnectionState(
                connection.Status == StreamingConnectionStatus.Active
                    ? SpotifyConnectionStatus.Connected
                    : SpotifyConnectionStatus.AuthorizationFailed,
                connection.AccountName,
                connection.Premium,
                connection.ConnectedAt);
    }

    private static string Shorten(string name)
    {
        // The column takes 512 characters; Spotify names are far shorter.
        return name.Length <= 512 ? name : name[..512];
    }
}
