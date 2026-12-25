namespace WaveMP.Service.Dtos;

/// <summary>
/// The YouTube connection of the profile (its Google account for the import of the playlists of YouTube Music),
/// without credentials.
/// </summary>
public sealed class YouTubeConnectionDto
{
    public required YouTubeConnectionStatusDto Status { get; init; }

    /// <summary>
    /// The name of the YouTube channel of the connected account (empty for an account without a channel); null without
    /// a connection.
    /// </summary>
    public string? AccountName { get; init; }

    /// <summary>
    /// When the account was connected; null without a connection.
    /// </summary>
    public DateTimeOffset? ConnectedAt { get; init; }
}
