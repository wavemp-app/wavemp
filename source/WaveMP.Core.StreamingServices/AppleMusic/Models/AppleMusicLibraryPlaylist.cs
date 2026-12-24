namespace WaveMP.Core.StreamingServices.AppleMusic.Models;

/// <summary>
/// A playlist of the library of the user at Apple Music.
/// </summary>
/// <param name="Id">The library ID, e.g. <c>p.ABC123</c>.</param>
/// <param name="Name">The name.</param>
/// <param name="ArtworkUrl">Its artwork as a thumbnail, if any.</param>
public sealed record AppleMusicLibraryPlaylist(string Id, string Name, string? ArtworkUrl);
