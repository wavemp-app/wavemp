namespace WaveMP.Service.Dtos;

/// <summary>
/// A service of "Search on ...": a default service or an own service of the admin, shown or hidden.
/// </summary>
public sealed class SearchServiceEntryDto
{
    public required SearchServiceDto Service { get; init; }

    /// <summary>
    /// Name of an own service (<c>Custom</c>, required there, at most 100 characters); null for the default services.
    /// </summary>
    public string? Name { get; init; }

    /// <summary>
    /// Address of the search page of an own service (<c>Custom</c>, required there, at most 2048 characters): an
    /// absolute http or https address that contains the placeholder <c>{query}</c> for the search terms, e.g.
    /// <c>https://example.com/search?q={query}</c>. Null for the default services.
    /// </summary>
    public string? UrlTemplate { get; init; }

    /// <summary>
    /// Whether the service is left out of "Search on ...".
    /// </summary>
    public required bool Hidden { get; init; }
}
