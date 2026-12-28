using WaveMP.Core.Settings.Validations;

namespace WaveMP.Core.SearchLinks.Links;

/// <summary>
/// Puts search terms into the address template of a service.
/// </summary>
public static class SearchLinkBuilder
{
    /// <summary>
    /// The template with every <c>{query}</c> replaced by the search terms, percent-encoded as one URI component
    /// (UTF-8; space as <c>%20</c>, also <c>&amp;</c>, <c>#</c>, <c>?</c>, <c>/</c> and quotes encoded). Where the
    /// placeholder lies in the path, a slash of the terms becomes a space, since many servers take an encoded slash
    /// in the path for a separator of the path (e.g. "AC/DC").
    /// </summary>
    public static string Build(string template, string query)
    {
        int placeholder = template.IndexOf(SearchServiceSettingsValidator.QueryPlaceholder, StringComparison.Ordinal);
        int queryStart = template.IndexOfAny(['?', '#']);
        bool inPath = placeholder >= 0 && (queryStart < 0 || placeholder < queryStart);
        string terms = inPath ? SearchQuery.Of(null, query.Replace('/', ' ')) : query;
        return template.Replace(
            SearchServiceSettingsValidator.QueryPlaceholder,
            Uri.EscapeDataString(terms),
            StringComparison.Ordinal);
    }
}
