namespace WaveMP.Service.Dtos;

/// <summary>
/// The search page of a song or an album on a service. Clients open it in a new browser tab.
/// </summary>
public sealed class SearchLinkDto
{
    public required SearchServiceDto Service { get; init; }

    /// <summary>
    /// Name of an own service of the admin (<c>Custom</c>); null for the default services.
    /// </summary>
    public string? Name { get; init; }

    /// <summary>
    /// Address of the search page with the search terms, percent-encoded.
    /// </summary>
    public required string Url { get; init; }
}
