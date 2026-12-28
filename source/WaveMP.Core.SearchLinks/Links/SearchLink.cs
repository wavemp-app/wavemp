using WaveMP.Core.Settings.Groups;

namespace WaveMP.Core.SearchLinks.Links;

/// <summary>
/// The search page of a service for a song or an album.
/// </summary>
/// <param name="Service">The service.</param>
/// <param name="Name">Name of an own service of the admin; <c>null</c> for a default service.</param>
/// <param name="Url">The address of the search page with the search terms.</param>
public sealed record SearchLink(SearchService Service, string? Name, string Url);
