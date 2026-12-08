namespace WaveMP.Service.Dtos;

/// <summary>
/// The Spotify connection of the profile, without credentials.
/// </summary>
public sealed class SpotifyConnectionDto
{
    public required SpotifyConnectionStatusDto Status { get; init; }

    /// <summary>
    /// The name of the connected account; null without a connection.
    /// </summary>
    public string? AccountName { get; init; }

    /// <summary>
    /// Whether the account has Spotify Premium, which Spotify requires to control the playback; null without a
    /// connection.
    /// </summary>
    public bool? Premium { get; init; }

    /// <summary>
    /// When the account was connected; null without a connection.
    /// </summary>
    public DateTimeOffset? ConnectedAt { get; init; }
}
