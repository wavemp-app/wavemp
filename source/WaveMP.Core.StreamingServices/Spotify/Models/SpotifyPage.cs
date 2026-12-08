namespace WaveMP.Core.StreamingServices.Spotify.Models;

/// <summary>
/// A page of a list of Spotify.
/// </summary>
/// <param name="Items">The items of the page.</param>
/// <param name="Offset">The position of the first item in the whole list.</param>
/// <param name="Limit">The page size asked for.</param>
/// <param name="Total">The number of items of the whole list.</param>
public sealed record SpotifyPage<T>(IReadOnlyList<T> Items, int Offset, int Limit, int Total);
