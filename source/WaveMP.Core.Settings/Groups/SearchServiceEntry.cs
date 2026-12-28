using System.Text.Json.Serialization;

namespace WaveMP.Core.Settings.Groups;

/// <summary>
/// A service of "Search on ...": a default service or an own service of the admin, which is shown or hidden.
/// </summary>
public sealed class SearchServiceEntry
{
    [JsonConverter(typeof(JsonStringEnumConverter<SearchService>))]
    public SearchService Service { get; init; }

    /// <summary>
    /// Name of an own service; <c>null</c> for the default services, whose names the clients know.
    /// </summary>
    public string? Name { get; init; }

    /// <summary>
    /// Address of the search page of an own service with the placeholder <c>{query}</c>; <c>null</c> for the default
    /// services.
    /// </summary>
    public string? UrlTemplate { get; init; }

    /// <summary>
    /// Whether the service is left out of "Search on ...".
    /// </summary>
    public bool Hidden { get; init; }
}
