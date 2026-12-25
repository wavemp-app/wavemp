using WaveMP.Core.StreamingServices.MediaServers.Models;
using WaveMP.Core.StreamingServices.Results;

namespace WaveMP.Core.StreamingServices.MediaServers;

/// <summary>
/// The official API of one kind of media server, read-only: the sign-in, the playlists of the account and their
/// songs. Nothing is changed on the server, and no audio is read.
/// </summary>
internal interface IMediaServerClient
{
    MediaServerKind Kind { get; }

    /// <summary>
    /// Checks what the user entered at the server and finds the server and the account.
    /// </summary>
    Task<MediaServerSignIn> SignInAsync(Uri address, MediaServerLogin login, CancellationToken cancellationToken);

    /// <summary>
    /// Checks the stored credential at the server: <see cref="StreamingStatus.AuthorizationFailed"/> if the server no
    /// longer accepts it.
    /// </summary>
    Task<StreamingResult<MediaServerIdentity>> CheckAsync(
        MediaServerCredential credential,
        CancellationToken cancellationToken);

    /// <summary>
    /// A page of the playlists of songs of the account.
    /// </summary>
    Task<StreamingResult<MediaServerPlaylistPage>> ListPlaylistsAsync(
        MediaServerCredential credential,
        int offset,
        int limit,
        CancellationToken cancellationToken);

    /// <summary>
    /// The name and the songs of a playlist, at most <paramref name="maxSongs"/> songs (else
    /// <see cref="MediaServerPlaylistSongs.TooLarge"/>).
    /// </summary>
    Task<StreamingResult<MediaServerPlaylistSongs>> ReadPlaylistAsync(
        MediaServerCredential credential,
        string playlistId,
        int maxSongs,
        CancellationToken cancellationToken);
}

/// <summary>
/// What happened to the connection of a media server.
/// </summary>
public enum MediaServerConnectStatus
{
    Connected,

    /// <summary>
    /// The address is no absolute HTTP or HTTPS address.
    /// </summary>
    InvalidAddress,

    /// <summary>
    /// The server did not accept the token, key, user name or password.
    /// </summary>
    Rejected,

    /// <summary>
    /// The server has no user of this name (Jellyfin, Emby).
    /// </summary>
    UserNotFound,

    /// <summary>
    /// The server does not support the sign-in WaveMP uses (Subsonic: only the password in the request, e.g. with
    /// LDAP).
    /// </summary>
    Unsupported,

    /// <summary>
    /// The server cannot be reached at the address or does not answer like a server of this kind.
    /// </summary>
    Unavailable,
}

/// <summary>
/// The result of a sign-in at a media server.
/// </summary>
public sealed record MediaServerSignIn(MediaServerConnectStatus Status, MediaServerIdentity? Identity = null)
{
    public static MediaServerSignIn Of(MediaServerConnectStatus status)
    {
        return new MediaServerSignIn(status);
    }

    /// <summary>
    /// The result of a request of the sign-in that failed.
    /// </summary>
    public static MediaServerSignIn Of(MediaServerOutcome outcome)
    {
        return Of(outcome is MediaServerOutcome.Unauthorized or MediaServerOutcome.Forbidden
            ? MediaServerConnectStatus.Rejected
            : MediaServerConnectStatus.Unavailable);
    }
}

internal static class MediaServerResults
{
    /// <summary>
    /// The failure of a request as the result of a call.
    /// </summary>
    public static StreamingResult<T> Failed<T>(MediaServerResponse response)
    {
        return StreamingResult<T>.Failed(
            response.Outcome switch
            {
                MediaServerOutcome.Unauthorized => StreamingStatus.AuthorizationFailed,
                MediaServerOutcome.Forbidden => StreamingStatus.Restricted,
                MediaServerOutcome.NotFound => StreamingStatus.NotFound,
                MediaServerOutcome.RateLimited => StreamingStatus.RateLimited,
                _ => StreamingStatus.Unavailable,
            },
            response.RetryAfter);
    }
}
