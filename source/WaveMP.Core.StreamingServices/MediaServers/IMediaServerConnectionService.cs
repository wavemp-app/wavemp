using WaveMP.Core.StreamingServices.Results;

namespace WaveMP.Core.StreamingServices.MediaServers;

/// <summary>
/// The connections of a profile to its self-hosted media servers (Plex, Jellyfin, Emby, Subsonic servers such as
/// Navidrome), at most one per kind, for the import of their playlists. The address and the credentials are stored
/// only encrypted and never returned. Every method only reads or changes the connections of the profile it names.
/// </summary>
public interface IMediaServerConnectionService
{
    /// <summary>
    /// The connection of every kind of server, in the order of <see cref="MediaServerKinds.All"/>.
    /// </summary>
    Task<IReadOnlyList<MediaServerConnectionState>> GetStatesAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Signs in at the server with what the user entered and, if the server accepts it, stores the connection in place
    /// of an earlier one of the same kind. A Subsonic password is not stored, only its token with a random salt.
    /// </summary>
    /// <exception cref="WaveMP.Data.Repositories.UserNotFoundException">The profile was deleted.</exception>
    Task<MediaServerConnectResult> ConnectAsync(
        Guid userId,
        MediaServerKind kind,
        MediaServerLogin login,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Asks the server whether it still accepts the connection and returns the state afterwards: a refused connection
    /// becomes <see cref="MediaServerConnectionStatus.AuthorizationFailed"/>, an accepted one works again.
    /// </summary>
    Task<StreamingResult<MediaServerConnectionState>> TestAsync(
        Guid userId,
        MediaServerKind kind,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes the connection with its stored address and credentials. Returns <c>false</c> if there was none.
    /// </summary>
    Task<bool> DisconnectAsync(Guid userId, MediaServerKind kind, CancellationToken cancellationToken = default);
}
