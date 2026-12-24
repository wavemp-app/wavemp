namespace WaveMP.Core.StreamingServices.Spotify.Models;

/// <summary>
/// The account at Spotify as it reports itself.
/// </summary>
/// <param name="Name">The display name, or the user ID without one.</param>
/// <param name="Premium">Whether it has Premium, which the playback commands need.</param>
/// <param name="Id">The Spotify user ID, if Spotify names it.</param>
public sealed record SpotifyAccount(string Name, bool Premium, string? Id = null);
