namespace WaveMP.Core.SearchLinks.Links;

/// <summary>
/// The search terms of a song or an album and its search pages on the services shown, in the order of the settings.
/// </summary>
public sealed record SearchLinkSet(string Query, IReadOnlyList<SearchLink> Links);
