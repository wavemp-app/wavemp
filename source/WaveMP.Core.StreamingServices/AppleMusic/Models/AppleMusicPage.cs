namespace WaveMP.Core.StreamingServices.AppleMusic.Models;

/// <summary>
/// A page of a list of the Apple Music API.
/// </summary>
/// <param name="Items">The items of the page that could be read.</param>
/// <param name="Offset">The position of the first item in the whole list.</param>
/// <param name="Total">The number of items of the whole list, if Apple names it.</param>
/// <param name="HasNext">Whether another page follows (Apple names the next one).</param>
public sealed record AppleMusicPage<T>(IReadOnlyList<T> Items, int Offset, int? Total, bool HasNext);
