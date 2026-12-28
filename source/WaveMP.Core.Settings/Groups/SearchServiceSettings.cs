namespace WaveMP.Core.Settings.Groups;

/// <summary>
/// Settings of "Search on ...": the services on which a song or an album can be searched, in the order of the menu,
/// each shown or hidden, and own services of the admin. Stored as the settings group <see cref="Key"/>. A default
/// service the stored list does not name (e.g. one added by a later version) follows the others, shown.
/// </summary>
public sealed class SearchServiceSettings
{
    /// <summary>
    /// Key of the settings group.
    /// </summary>
    public const string Key = "search-services";

    /// <summary>
    /// The default services in their default order.
    /// </summary>
    public static IReadOnlyList<SearchService> DefaultServices { get; } =
    [
        SearchService.YouTube,
        SearchService.YouTubeMusic,
        SearchService.AppleMusic,
        SearchService.AmazonMusic,
        SearchService.Spotify,
        SearchService.Deezer,
        SearchService.Tidal,
        SearchService.Qobuz,
        SearchService.Bandcamp,
        SearchService.MusicBrainz,
        SearchService.Discogs,
    ];

    /// <summary>
    /// The services in the order of the menu.
    /// </summary>
    public IReadOnlyList<SearchServiceEntry> Services { get; init; } =
        [.. DefaultServices.Select(service => new SearchServiceEntry { Service = service })];
}
