using Microsoft.Extensions.Logging;
using WaveMP.Core.StreamingServices.MediaServers.Models;
using WaveMP.Core.StreamingServices.Results;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.StreamingServices.MediaServers;

internal sealed class MediaServerConnectionService(
    IStreamingConnectionRepository connections,
    IMediaServerCredentialProtector protector,
    MediaServerAccess access,
    TimeProvider timeProvider,
    ILogger<MediaServerConnectionService> logger) : IMediaServerConnectionService
{
    /// <summary>
    /// Longest name of an account or server that is stored and shown, far above the names of real servers.
    /// </summary>
    private const int MaxNameLength = 200;

    public async Task<IReadOnlyList<MediaServerConnectionState>> GetStatesAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        List<MediaServerConnectionState> states = [];
        foreach (MediaServerKind kind in MediaServerKinds.All)
        {
            StreamingConnection? connection = await connections.FindAsync(
                userId,
                MediaServerKinds.ServiceOf(kind),
                cancellationToken);
            states.Add(StateOf(kind, connection));
        }

        return states;
    }

    public async Task<MediaServerConnectResult> ConnectAsync(
        Guid userId,
        MediaServerKind kind,
        MediaServerLogin login,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(login);
        if (MediaServerAddresses.Parse(login.Address) is not { } address)
        {
            return new MediaServerConnectResult(MediaServerConnectStatus.InvalidAddress);
        }

        // A token or key goes into a header; a Subsonic password keeps its spaces.
        string secret = login.Secret.Trim();
        bool quoted = kind != MediaServerKind.Subsonic && secret.Contains('"', StringComparison.Ordinal);
        if (secret.Length == 0 || secret.Any(char.IsControl) || quoted)
        {
            return new MediaServerConnectResult(MediaServerConnectStatus.Rejected);
        }

        MediaServerLogin cleaned = new(
            login.Address,
            login.UserName?.Trim(),
            kind == MediaServerKind.Subsonic ? login.Secret : secret);
        MediaServerSignIn signIn = await access.ClientOf(kind).SignInAsync(address, cleaned, cancellationToken);
        if (signIn is not { Status: MediaServerConnectStatus.Connected, Identity: { } identity })
        {
            logger.LogInformation("The {Kind} server refused a connection ({Status})", kind, signIn.Status);
            return new MediaServerConnectResult(signIn.Status);
        }

        MediaServerCredential credential = new(
            kind,
            address,
            identity.Secret,
            identity.Salt,
            UserNameOf(kind, identity.UserName),
            identity.UserId,
            Display(identity.ServerName),
            MediaServerAddresses.KeyOf(kind, identity.ServerId));
        StreamingConnection saved = await connections.SaveAsync(
            new StreamingConnection
            {
                Id = Guid.CreateVersion7(),
                UserId = userId,
                Service = MediaServerKinds.ServiceOf(kind),
                AccountName = Display(identity.UserName ?? identity.ServerName),
                Premium = false,
                ProtectedCredential = protector.Protect(credential),
                Status = StreamingConnectionStatus.Active,
                ConnectedAt = timeProvider.GetUtcNow(),
            },
            cancellationToken);
        logger.LogInformation("Media server {Kind} connected for profile {UserId}", kind, userId);
        return new MediaServerConnectResult(MediaServerConnectStatus.Connected, StateOf(kind, saved, credential));
    }

    public async Task<StreamingResult<MediaServerConnectionState>> TestAsync(
        Guid userId,
        MediaServerKind kind,
        CancellationToken cancellationToken = default)
    {
        StreamingConnection? connection = await connections.FindAsync(
            userId,
            MediaServerKinds.ServiceOf(kind),
            cancellationToken);
        if (connection is null)
        {
            return StreamingResult<MediaServerConnectionState>.Failed(StreamingStatus.NotConnected);
        }

        if (protector.Unprotect(connection.ProtectedCredential) is not { } credential || credential.Kind != kind)
        {
            return await FailedAsync(kind, connection, cancellationToken);
        }

        StreamingResult<MediaServerIdentity> checkedIdentity = await access.ClientOf(kind).CheckAsync(
            credential,
            cancellationToken);
        if (checkedIdentity.Status == StreamingStatus.AuthorizationFailed)
        {
            return await FailedAsync(kind, connection, cancellationToken);
        }

        if (!checkedIdentity.IsDone)
        {
            return checkedIdentity.As<MediaServerConnectionState>();
        }

        MediaServerIdentity identity = checkedIdentity.Value;
        if (MediaServerAddresses.KeyOf(kind, identity.ServerId) != credential.ServerKey)
        {
            // Another server answers at the address now; its playlists are not those of the connection.
            logger.LogInformation("Another {Kind} server answers at the address of a connection", kind);
            return await FailedAsync(kind, connection, cancellationToken);
        }

        MediaServerCredential updated = credential with
        {
            ServerName = Display(identity.ServerName),
            UserName = UserNameOf(kind, identity.UserName) ?? credential.UserName,
        };
        string accountName = Display(updated.UserName ?? updated.ServerName);
        if (updated != credential)
        {
            await connections.SetCredentialAsync(connection.Id, protector.Protect(updated), cancellationToken);
        }

        await connections.SetAccountAsync(connection.Id, accountName, false, cancellationToken);
        connection.AccountName = accountName;
        connection.Status = StreamingConnectionStatus.Active;
        return StreamingResult<MediaServerConnectionState>.Done(StateOf(kind, connection, updated));
    }

    public async Task<bool> DisconnectAsync(
        Guid userId,
        MediaServerKind kind,
        CancellationToken cancellationToken = default)
    {
        bool removed = await connections.DeleteAsync(userId, MediaServerKinds.ServiceOf(kind), cancellationToken);
        if (removed)
        {
            logger.LogInformation("Media server {Kind} disconnected for profile {UserId}", kind, userId);
        }

        return removed;
    }

    private async Task<StreamingResult<MediaServerConnectionState>> FailedAsync(
        MediaServerKind kind,
        StreamingConnection connection,
        CancellationToken cancellationToken)
    {
        await connections.SetStatusAsync(
            connection.Id,
            StreamingConnectionStatus.AuthorizationFailed,
            cancellationToken);
        connection.Status = StreamingConnectionStatus.AuthorizationFailed;
        return StreamingResult<MediaServerConnectionState>.Done(StateOf(kind, connection));
    }

    private MediaServerConnectionState StateOf(
        MediaServerKind kind,
        StreamingConnection? connection,
        MediaServerCredential? credential = null)
    {
        if (connection is null)
        {
            return new MediaServerConnectionState(kind, MediaServerConnectionStatus.NotConnected);
        }

        credential ??= protector.Unprotect(connection.ProtectedCredential);
        bool readable = credential is not null && credential.Kind == kind;
        return new MediaServerConnectionState(
            kind,
            connection.Status == StreamingConnectionStatus.Active && readable
                ? MediaServerConnectionStatus.Connected
                : MediaServerConnectionStatus.AuthorizationFailed,
            readable ? Display(credential!.ServerName) : null,
            readable && credential!.UserName is { } userName ? Display(userName) : null,
            connection.ConnectedAt);
    }

    /// <summary>
    /// A name of a server or an account as the called server sent it, for storing and showing: without control
    /// characters and white space at the ends, at most <see cref="MaxNameLength"/> characters.
    /// </summary>
    private static string Display(string name)
    {
        string cleaned = string.Concat(name.Where(character => !char.IsControl(character))).Trim();
        if (cleaned.Length <= MaxNameLength)
        {
            return cleaned;
        }

        // A character outside the basic plane is not cut in half.
        int length = char.IsHighSurrogate(cleaned[MaxNameLength - 1]) ? MaxNameLength - 1 : MaxNameLength;
        return cleaned[..length].TrimEnd();
    }

    /// <summary>
    /// The user name to store: the one of a Subsonic server as it is, since every request sends it; the one Jellyfin
    /// and Emby name, which is only shown, cleaned (see <see cref="Display"/>).
    /// </summary>
    private static string? UserNameOf(MediaServerKind kind, string? userName)
    {
        return kind == MediaServerKind.Subsonic || userName is null ? userName : Display(userName);
    }
}
