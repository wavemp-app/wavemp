namespace WaveMP.Service.Dtos;

/// <summary>
/// The connections of the profile to its media servers, one per kind.
/// </summary>
public sealed class MediaServersDto
{
    /// <summary>
    /// Every kind of server in a fixed order: Plex, Jellyfin, Emby, Subsonic.
    /// </summary>
    public required IReadOnlyList<MediaServerDto> Servers { get; init; }
}
