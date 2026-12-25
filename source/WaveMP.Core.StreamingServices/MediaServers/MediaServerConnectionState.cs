namespace WaveMP.Core.StreamingServices.MediaServers;

/// <summary>
/// The state of the connection of a profile to a kind of media server.
/// </summary>
public enum MediaServerConnectionStatus
{
    /// <summary>
    /// The profile has not connected a server of this kind.
    /// </summary>
    NotConnected,

    /// <summary>
    /// A server is connected.
    /// </summary>
    Connected,

    /// <summary>
    /// The server no longer accepts the stored token, key or password (or the stored credentials cannot be read); the
    /// profile connects it again.
    /// </summary>
    AuthorizationFailed,
}

/// <summary>
/// The connection of a profile to a kind of media server, without its address and credentials.
/// </summary>
/// <param name="Kind">The kind of server.</param>
/// <param name="Status">The state.</param>
/// <param name="ServerName">The name of the server as it names itself; <c>null</c> without a connection.</param>
/// <param name="AccountName">The user at the server; <c>null</c> for Plex and without a connection.</param>
/// <param name="ConnectedAt">When the server was connected.</param>
public sealed record MediaServerConnectionState(
    MediaServerKind Kind,
    MediaServerConnectionStatus Status,
    string? ServerName = null,
    string? AccountName = null,
    DateTimeOffset? ConnectedAt = null)
{
    /// <summary>
    /// Whether the server names the ratings of the songs (see <see cref="MediaServerKinds.OffersRatings"/>).
    /// </summary>
    public bool OffersRatings => MediaServerKinds.OffersRatings(Kind);

    /// <summary>
    /// Whether the server names the plays of the songs.
    /// </summary>
    public bool OffersPlayCounts => MediaServerKinds.OffersPlayCounts(Kind);
}

/// <summary>
/// The result of a connection of a media server.
/// </summary>
public sealed record MediaServerConnectResult(
    MediaServerConnectStatus Status,
    MediaServerConnectionState? State = null);
