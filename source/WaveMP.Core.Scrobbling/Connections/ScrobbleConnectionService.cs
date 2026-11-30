using Microsoft.Extensions.Options;
using WaveMP.Core.Scrobbling.Clients;
using WaveMP.Core.Scrobbling.Credentials;
using WaveMP.Core.Scrobbling.Options;
using WaveMP.Core.Scrobbling.Queues;
using WaveMP.Core.ServiceKeys.Definitions;
using WaveMP.Core.ServiceKeys.Services;
using WaveMP.Core.ServiceKeys.Values;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Scrobbling.Connections;

internal sealed class ScrobbleConnectionService(
    IScrobbleRepository repository,
    IScrobbleSender sender,
    IScrobbleCredentialProtector protector,
    ScrobbleQueueSignal signal,
    TimeProvider timeProvider,
    IServiceKeyProvider keys,
    IOptions<ScrobblingOptions> options) : IScrobbleConnectionService
{
    public async Task<IReadOnlyList<ScrobbleServiceState>> GetStatesAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<ScrobbleConnection> connections =
            await repository.ListConnectionsAsync(userId, cancellationToken);
        IReadOnlyDictionary<Guid, int> queued = await repository.CountQueuedAsync(userId, cancellationToken);
        ServiceKeyValues? lastFm = await LastFmAccountAsync(cancellationToken);
        return [.. Enum.GetValues<ScrobbleService>().Select(service =>
        {
            ScrobbleConnection? connection = connections.FirstOrDefault(stored => stored.Service == service);
            return State(
                service,
                connection,
                connection is null ? 0 : queued.GetValueOrDefault(connection.Id),
                lastFm);
        })];
    }

    public async Task<ScrobbleConnectResult> ConnectAsync(
        Guid userId,
        ScrobbleService service,
        string token,
        CancellationToken cancellationToken = default)
    {
        ServiceKeyValues? lastFm = await LastFmAccountAsync(cancellationToken);
        if (!IsAvailable(service, lastFm))
        {
            return new ScrobbleConnectResult(ScrobbleConnectStatus.NotConfigured, null);
        }

        ScrobbleAuthorization authorization = await sender.AuthorizeAsync(service, token.Trim(), cancellationToken);
        if (!authorization.IsAuthorized)
        {
            return new ScrobbleConnectResult(
                authorization.Status == ScrobbleAuthorizationStatus.Invalid
                    ? ScrobbleConnectStatus.InvalidToken
                    : ScrobbleConnectStatus.ServiceUnavailable,
                null);
        }

        DateTimeOffset now = timeProvider.GetUtcNow();
        ScrobbleConnection saved = await repository.SaveConnectionAsync(
            new ScrobbleConnection
            {
                Id = Guid.CreateVersion7(now),
                UserId = userId,
                Service = service,
                AccountName = authorization.AccountName,
                ProtectedCredential = protector.Protect(authorization.Credential),
                Status = ScrobbleConnectionStatus.Active,
                ConnectedAt = now,
            },
            cancellationToken);

        // Scrobbles that waited for a new authorization go out now.
        signal.Notify();
        IReadOnlyDictionary<Guid, int> queued = await repository.CountQueuedAsync(userId, cancellationToken);
        return new ScrobbleConnectResult(
            ScrobbleConnectStatus.Connected,
            State(service, saved, queued.GetValueOrDefault(saved.Id), lastFm));
    }

    public Task<bool> DisconnectAsync(
        Guid userId,
        ScrobbleService service,
        CancellationToken cancellationToken = default)
    {
        return repository.DeleteConnectionAsync(userId, service, cancellationToken);
    }

    public async Task<ScrobbleTestResult> TestAsync(
        Guid userId,
        ScrobbleService service,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<ScrobbleConnection> connections =
            await repository.ListConnectionsAsync(userId, cancellationToken);
        ScrobbleConnection? connection = connections.FirstOrDefault(stored => stored.Service == service);
        if (connection is null)
        {
            return new ScrobbleTestResult(
                ScrobbleTestStatus.NotConnected,
                await StateAsync(userId, service, null, cancellationToken));
        }

        ScrobbleTestStatus status;
        ScrobbleConnectionStatus changed = connection.Status;
        if (protector.Unprotect(connection.ProtectedCredential) is not { } credential)
        {
            status = ScrobbleTestStatus.Unreadable;
            changed = ScrobbleConnectionStatus.AuthorizationFailed;
        }
        else
        {
            ScrobbleAuthorization access = await sender.CheckAsync(service, credential, cancellationToken);
            (status, changed) = access.Status switch
            {
                ScrobbleAuthorizationStatus.Authorized => (ScrobbleTestStatus.Working, ScrobbleConnectionStatus.Active),
                ScrobbleAuthorizationStatus.Invalid => (
                    ScrobbleTestStatus.Rejected,
                    ScrobbleConnectionStatus.AuthorizationFailed),
                _ => (ScrobbleTestStatus.Unavailable, connection.Status),
            };
        }

        if (changed != connection.Status)
        {
            await repository.SetConnectionStatusAsync(connection.Id, changed, cancellationToken);
            connection.Status = changed;
            if (changed == ScrobbleConnectionStatus.Active)
            {
                // Scrobbles that waited while the access was marked as rejected go out now.
                signal.Notify();
            }
        }

        return new ScrobbleTestResult(status, await StateAsync(userId, service, connection, cancellationToken));
    }

    private async Task<ScrobbleServiceState> StateAsync(
        Guid userId,
        ScrobbleService service,
        ScrobbleConnection? connection,
        CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<Guid, int> queued = await repository.CountQueuedAsync(userId, cancellationToken);
        return State(
            service,
            connection,
            connection is null ? 0 : queued.GetValueOrDefault(connection.Id),
            await LastFmAccountAsync(cancellationToken));
    }

    private ScrobbleServiceState State(
        ScrobbleService service,
        ScrobbleConnection? connection,
        int queued,
        ServiceKeyValues? lastFm)
    {
        bool available = IsAvailable(service, lastFm);
        return new ScrobbleServiceState(
            service,
            available,
            connection,
            queued,
            available && service == ScrobbleService.LastFm ? LastFmAuthorizationUrl(lastFm!) : null);
    }

    private Task<ServiceKeyValues?> LastFmAccountAsync(CancellationToken cancellationToken)
    {
        return keys.GetAsync(ExternalService.LastFm, cancellationToken);
    }

    private static bool IsAvailable(ScrobbleService service, ServiceKeyValues? lastFm)
    {
        return service != ScrobbleService.LastFm || lastFm?[ServiceKeyField.ApiKey] is not null;
    }

    /// <summary>
    /// The page of the web authentication of Last.fm with the API key of WaveMP.
    /// </summary>
    private Uri LastFmAuthorizationUrl(ServiceKeyValues lastFm)
    {
        UriBuilder builder = new(options.Value.LastFmAuthorizationUrl)
        {
            Query = "api_key=" + Uri.EscapeDataString(lastFm.Get(ServiceKeyField.ApiKey).Trim()),
        };
        return builder.Uri;
    }
}
