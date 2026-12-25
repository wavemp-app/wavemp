namespace WaveMP.Core.StreamingServices.YouTube;

/// <summary>
/// The state of the YouTube connection of a profile.
/// </summary>
public enum YouTubeConnectionStatus
{
    /// <summary>
    /// The server has no OAuth client of Google (or its keys cannot be read); an admin enters it.
    /// </summary>
    NotConfigured,

    /// <summary>
    /// The client is entered, but the profile has not connected its Google account.
    /// </summary>
    NotConnected,

    /// <summary>
    /// An account is connected.
    /// </summary>
    Connected,

    /// <summary>
    /// Google no longer accepts the connection (access removed, refresh token expired, or the client of the server
    /// changed); the profile has to connect again.
    /// </summary>
    AuthorizationFailed,
}

/// <summary>
/// The YouTube connection of a profile, without credentials.
/// </summary>
/// <param name="Status">The state.</param>
/// <param name="AccountName">The name of the YouTube channel of the account; empty for an account without
/// channel.</param>
/// <param name="ConnectedAt">When the account was connected.</param>
public sealed record YouTubeConnectionState(
    YouTubeConnectionStatus Status,
    string? AccountName = null,
    DateTimeOffset? ConnectedAt = null);

/// <summary>
/// The address at Google on which the user allows WaveMP to read the YouTube account.
/// </summary>
/// <param name="Url">The address to open.</param>
/// <param name="ExpiresAt">Until when the answer of Google is accepted.</param>
public sealed record YouTubeAuthorization(Uri Url, DateTimeOffset ExpiresAt);

/// <summary>
/// What happened to a connection of a Google account.
/// </summary>
public enum YouTubeConnectStatus
{
    Connected,

    /// <summary>
    /// The server has no OAuth client of Google.
    /// </summary>
    NotConfigured,

    /// <summary>
    /// The state is not one of this profile, was changed or expired.
    /// </summary>
    InvalidState,

    /// <summary>
    /// Google did not accept the code (e.g. used before, or another redirect address), or the account did not allow
    /// the read access.
    /// </summary>
    Rejected,

    /// <summary>
    /// Google cannot be reached.
    /// </summary>
    Unavailable,
}

/// <summary>
/// The result of a connection of a Google account.
/// </summary>
public sealed record YouTubeConnectResult(YouTubeConnectStatus Status, YouTubeConnectionState? State = null);
