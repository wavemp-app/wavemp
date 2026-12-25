namespace WaveMP.Service.Dtos;

/// <summary>
/// The connection of the profile to a kind of media server. Its address, token, key and password are never returned.
/// </summary>
public sealed class MediaServerDto
{
    public required MediaServerKindDto Kind { get; init; }

    public required MediaServerConnectionStatusDto Status { get; init; }

    /// <summary>
    /// The name of the server as it names itself; null without a connection.
    /// </summary>
    public string? ServerName { get; init; }

    /// <summary>
    /// The user at the server; null for Plex and without a connection.
    /// </summary>
    public string? AccountName { get; init; }

    /// <summary>
    /// When the server was connected; null without a connection.
    /// </summary>
    public DateTimeOffset? ConnectedAt { get; init; }

    /// <summary>
    /// Whether the server names the ratings of its songs (Plex, Subsonic), which ImportMediaServerStatistics takes
    /// over.
    /// </summary>
    public required bool OffersRatings { get; init; }

    /// <summary>
    /// Whether the server names how often the songs were played.
    /// </summary>
    public required bool OffersPlayCounts { get; init; }
}
