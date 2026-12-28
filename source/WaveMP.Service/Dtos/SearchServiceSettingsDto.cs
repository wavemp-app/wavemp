namespace WaveMP.Service.Dtos;

/// <summary>
/// Settings of "Search on ...": the services in the order of the menu, each shown or hidden. Every default service
/// is in the list once; own services of the admin come where the admin put them. The list is short, so it is not
/// paged.
/// </summary>
public sealed class SearchServiceSettingsDto
{
    public required IReadOnlyList<SearchServiceEntryDto> Services { get; init; }
}
