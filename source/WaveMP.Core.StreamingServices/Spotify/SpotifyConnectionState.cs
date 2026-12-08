namespace WaveMP.Core.StreamingServices.Spotify;

/// <summary>
/// The state of the Spotify connection of a profile.
/// </summary>
public enum SpotifyConnectionStatus
{
    /// <summary>
    /// The profile has not entered its developer app (or its keys cannot be read).
    /// </summary>
    NotConfigured,

    /// <summary>
    /// The app is entered, but no account is connected.
    /// </summary>
    NotConnected,

    /// <summary>
    /// An account is connected.
    /// </summary>
    Connected,

    /// <summary>
    /// Spotify no longer accepts the connection; the profile has to connect again.
    /// </summary>
    AuthorizationFailed,
}

/// <summary>
/// The Spotify connection of a profile, without credentials.
/// </summary>
/// <param name="Status">The state.</param>
/// <param name="AccountName">The name of the connected account.</param>
/// <param name="Premium">Whether the account has Premium, as Spotify reported it.</param>
/// <param name="ConnectedAt">When the account was connected.</param>
public sealed record SpotifyConnectionState(
    SpotifyConnectionStatus Status,
    string? AccountName = null,
    bool? Premium = null,
    DateTimeOffset? ConnectedAt = null);

/// <summary>
/// The address at Spotify on which the user allows WaveMP to act for the account.
/// </summary>
/// <param name="Url">The address to open.</param>
/// <param name="ExpiresAt">Until when the answer of Spotify is accepted.</param>
public sealed record SpotifyAuthorization(Uri Url, DateTimeOffset ExpiresAt);

/// <summary>
/// What happened to a connection of a Spotify account.
/// </summary>
public enum SpotifyConnectStatus
{
    Connected,

    /// <summary>
    /// The profile has no developer app.
    /// </summary>
    NotConfigured,

    /// <summary>
    /// The state is not one of this profile, was changed or expired.
    /// </summary>
    InvalidState,

    /// <summary>
    /// Spotify did not accept the code (e.g. used before, or another redirect address).
    /// </summary>
    Rejected,

    /// <summary>
    /// Spotify cannot be reached.
    /// </summary>
    Unavailable,
}

/// <summary>
/// The result of a connection of a Spotify account.
/// </summary>
public sealed record SpotifyConnectResult(SpotifyConnectStatus Status, SpotifyConnectionState? State = null);
