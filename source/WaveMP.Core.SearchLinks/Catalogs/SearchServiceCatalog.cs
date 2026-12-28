using WaveMP.Core.SearchLinks.Links;
using WaveMP.Core.Settings.Groups;

namespace WaveMP.Core.SearchLinks.Catalogs;

/// <summary>
/// The public search pages of the default services, as address templates with the placeholder <c>{query}</c>. Only
/// pages anyone can open in a browser, without API keys.
/// </summary>
public static class SearchServiceCatalog
{
    /// <summary>
    /// The address template of a default service for a song or an album; <c>null</c> for
    /// <see cref="SearchService.Custom"/>. MusicBrainz and Discogs search songs and albums on different pages, the
    /// other services search everything at once.
    /// </summary>
    public static string? TemplateOf(SearchService service, SearchSubjectKind kind)
    {
        return service switch
        {
            SearchService.YouTube => "https://www.youtube.com/results?search_query={query}",
            SearchService.YouTubeMusic => "https://music.youtube.com/search?q={query}",
            SearchService.AppleMusic => "https://music.apple.com/search?term={query}",
            SearchService.AmazonMusic => "https://music.amazon.com/search/{query}",
            SearchService.Spotify => "https://open.spotify.com/search/{query}",
            SearchService.Deezer => "https://www.deezer.com/search/{query}",
            SearchService.Tidal => "https://tidal.com/search?q={query}",
            SearchService.Qobuz => "https://www.qobuz.com/us-en/search?q={query}",
            SearchService.Bandcamp => "https://bandcamp.com/search?q={query}",
            SearchService.MusicBrainz => kind == SearchSubjectKind.Album
                ? "https://musicbrainz.org/search?query={query}&type=release_group&method=indexed"
                : "https://musicbrainz.org/search?query={query}&type=recording&method=indexed",
            SearchService.Discogs => kind == SearchSubjectKind.Album
                ? "https://www.discogs.com/search/?q={query}&type=master"
                : "https://www.discogs.com/search/?q={query}&type=all",
            _ => null,
        };
    }
}
