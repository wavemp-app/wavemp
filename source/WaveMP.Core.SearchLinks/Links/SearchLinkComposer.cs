using WaveMP.Core.SearchLinks.Catalogs;
using WaveMP.Core.Settings.Groups;

namespace WaveMP.Core.SearchLinks.Links;

/// <summary>
/// The search pages of a song or an album on the services the settings show, in their order.
/// </summary>
public static class SearchLinkComposer
{
    public static SearchLinkSet Compose(
        SearchServiceSettings settings,
        SearchSubjectKind kind,
        string? artist,
        string title)
    {
        string query = SearchQuery.Of(artist, title);
        List<SearchLink> links = [];
        foreach (SearchServiceEntry entry in settings.Services)
        {
            if (entry.Hidden)
            {
                continue;
            }

            string? template = entry.Service == SearchService.Custom
                ? entry.UrlTemplate
                : SearchServiceCatalog.TemplateOf(entry.Service, kind);
            if (string.IsNullOrEmpty(template))
            {
                continue;
            }

            links.Add(new SearchLink(
                entry.Service,
                entry.Service == SearchService.Custom ? entry.Name : null,
                SearchLinkBuilder.Build(template, query)));
        }

        return new SearchLinkSet(query, links);
    }
}
