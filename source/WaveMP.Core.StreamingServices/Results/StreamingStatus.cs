namespace WaveMP.Core.StreamingServices.Results;

/// <summary>
/// What happened to a request to a streaming service made for a profile.
/// </summary>
public enum StreamingStatus
{
    /// <summary>
    /// The service did it; the result carries its answer.
    /// </summary>
    Done,

    /// <summary>
    /// The keys the service needs are not set (Spotify: the developer app of the profile; Apple Music: the MusicKit
    /// key of the server), or the stored ones cannot be read.
    /// </summary>
    NotConfigured,

    /// <summary>
    /// The profile has not connected its account.
    /// </summary>
    NotConnected,

    /// <summary>
    /// The service no longer accepts the connection (access removed, or the developer app of the profile changed);
    /// the profile has to connect again.
    /// </summary>
    AuthorizationFailed,

    /// <summary>
    /// The account needs a subscription to be controlled (Spotify: Premium).
    /// </summary>
    PremiumRequired,

    /// <summary>
    /// No device of the account is active, so there is nothing to control; a device has to be chosen or opened first.
    /// </summary>
    NoActiveDevice,

    /// <summary>
    /// The playlist, album or device does not exist (any more) at the service.
    /// </summary>
    NotFound,

    /// <summary>
    /// The service does not allow it for this account or item, e.g. the songs of a playlist of another user or a
    /// command the device does not support.
    /// </summary>
    Restricted,

    /// <summary>
    /// The service limits the requests for now; see <see cref="StreamingResult{T}.RetryAfter"/>.
    /// </summary>
    RateLimited,

    /// <summary>
    /// The service cannot be reached or gave no usable answer.
    /// </summary>
    Unavailable,

    /// <summary>
    /// The return address of a sign-in is not one of the server: another path than the callback page of the service,
    /// user info, a query or a fragment, or no HTTP or HTTPS address.
    /// </summary>
    InvalidReturnAddress,
}
