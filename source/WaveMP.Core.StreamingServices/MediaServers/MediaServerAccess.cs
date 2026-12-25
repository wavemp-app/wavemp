using WaveMP.Core.StreamingServices.Results;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.StreamingServices.MediaServers;

/// <summary>
/// The stored connection of a profile to a media server with its decrypted credential and the client of its kind.
/// </summary>
internal sealed record MediaServerSession(
    StreamingConnection Connection,
    MediaServerCredential Credential,
    IMediaServerClient Client);

/// <summary>
/// Opens the connection of a profile to a media server and marks it as failed when the server refuses it.
/// </summary>
internal sealed class MediaServerAccess(
    IStreamingConnectionRepository connections,
    IMediaServerCredentialProtector protector,
    IEnumerable<IMediaServerClient> clients)
{
    private readonly IReadOnlyDictionary<MediaServerKind, IMediaServerClient> _clients =
        clients.ToDictionary(client => client.Kind);

    public IMediaServerClient ClientOf(MediaServerKind kind)
    {
        return _clients[kind];
    }

    /// <summary>
    /// The connection of the profile: <see cref="StreamingStatus.NotConnected"/> without one,
    /// <see cref="StreamingStatus.AuthorizationFailed"/> for one the server refused or whose credential cannot be read.
    /// </summary>
    public async Task<StreamingResult<MediaServerSession>> OpenAsync(
        Guid userId,
        MediaServerKind kind,
        CancellationToken cancellationToken)
    {
        StreamingConnection? connection = await connections.FindAsync(
            userId,
            MediaServerKinds.ServiceOf(kind),
            cancellationToken);
        if (connection is null)
        {
            return StreamingResult<MediaServerSession>.Failed(StreamingStatus.NotConnected);
        }

        if (protector.Unprotect(connection.ProtectedCredential) is not { } credential || credential.Kind != kind)
        {
            return StreamingResult<MediaServerSession>.Failed(StreamingStatus.AuthorizationFailed);
        }

        return connection.Status == StreamingConnectionStatus.Active
            ? StreamingResult<MediaServerSession>.Done(new MediaServerSession(connection, credential, ClientOf(kind)))
            : StreamingResult<MediaServerSession>.Failed(StreamingStatus.AuthorizationFailed);
    }

    /// <summary>
    /// The result of a request; a refused credential marks the connection as failed, so the profile connects again.
    /// </summary>
    public async Task<StreamingResult<T>> CheckedAsync<T>(
        MediaServerSession session,
        StreamingResult<T> result,
        CancellationToken cancellationToken)
    {
        if (result.Status == StreamingStatus.AuthorizationFailed)
        {
            await connections.SetStatusAsync(
                session.Connection.Id,
                StreamingConnectionStatus.AuthorizationFailed,
                cancellationToken);
        }

        return result;
    }
}
