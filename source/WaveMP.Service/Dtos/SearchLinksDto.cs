namespace WaveMP.Service.Dtos;

/// <summary>
/// The search pages of a song, an album or a wanted song on the services of "Search on ..." that the admin shows, in
/// the order of the settings. The list is short, so it is not paged.
/// </summary>
public sealed class SearchLinksDto
{
    /// <summary>
    /// The search terms: artist and title, e.g. <c>Artist Title</c> (album title for an album; the title alone without
    /// a known artist or for a compilation).
    /// </summary>
    public required string Query { get; init; }

    /// <summary>
    /// The search pages; empty if the admin hid every service.
    /// </summary>
    public required IReadOnlyList<SearchLinkDto> Links { get; init; }
}
