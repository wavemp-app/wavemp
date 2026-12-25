namespace WaveMP.Service.Dtos;

/// <summary>
/// A page of the playlists of a streaming service. Spotify and Apple Music page by offset (nextOffset), YouTube by
/// token (nextPageToken); the other value is always null.
/// </summary>
public sealed class ServicePlaylistPageDto
{
    public required IReadOnlyList<ServicePlaylistDto> Items { get; init; }

    /// <summary>
    /// The offset of the next page (Spotify, Apple Music); null on the last page.
    /// </summary>
    public int? NextOffset { get; init; }

    /// <summary>
    /// The token of the next page (YouTube), passed as pageToken; null on the last page.
    /// </summary>
    public string? NextPageToken { get; init; }
}
