namespace WaveMP.Core.StreamingServices.Spotify.Models;

/// <summary>
/// The artwork of an item as Spotify serves it: addresses of its pictures, loaded by the client directly from Spotify
/// and never stored by WaveMP.
/// </summary>
/// <param name="Url">The largest picture, for the player.</param>
/// <param name="ThumbnailUrl">The smallest picture that still fills a list row.</param>
public sealed record SpotifyImage(string Url, string ThumbnailUrl);
