namespace WaveMP.Service.Dtos;

/// <summary>
/// A page of the playlists of a streaming service.
/// </summary>
public sealed class ServicePlaylistPageDto
{
    public required IReadOnlyList<ServicePlaylistDto> Items { get; init; }

    /// <summary>
    /// The offset of the next page; null on the last page.
    /// </summary>
    public int? NextOffset { get; init; }
}
