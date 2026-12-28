namespace WaveMP.Service.Dtos;

/// <summary>
/// Changes the settings of "Search on ...". Missing or null values stay unchanged.
/// </summary>
public sealed class UpdateSearchServiceSettingsDto
{
    /// <summary>
    /// The services in their new order; replaces the whole list. Each default service at most once (a default service
    /// left out follows the others, shown), at most 20 own services.
    /// </summary>
    public IReadOnlyList<SearchServiceEntryDto?>? Services { get; init; }
}
