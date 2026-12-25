namespace WaveMP.Core.StreamingServices.YouTube.Models;

/// <summary>
/// A page of a list of the YouTube Data API.
/// </summary>
/// <param name="Items">The items of the page.</param>
/// <param name="NextPageToken">The token of the next page; <c>null</c> on the last page.</param>
/// <param name="Total">The number of items of the whole list, if YouTube names it.</param>
public sealed record YouTubePage<T>(IReadOnlyList<T> Items, string? NextPageToken, int? Total);
