namespace WaveMP.Core.StreamingServices.AppleMusic.Models;

/// <summary>
/// A song of a playlist of the library of the user at Apple Music.
/// </summary>
/// <param name="Name">The title.</param>
/// <param name="Artist">The name of its artist (one text, also for several), if any.</param>
/// <param name="Album">The name of its album, if any.</param>
/// <param name="Duration">The length, if known.</param>
public sealed record AppleMusicLibrarySong(string Name, string? Artist, string? Album, TimeSpan? Duration);
