namespace WaveMP.Core.StreamingServices.Spotify.Models;

/// <summary>
/// What plays at Spotify for the account.
/// </summary>
/// <param name="IsActive">Whether a device plays or is paused; without one the rest is empty.</param>
/// <param name="IsPlaying">Whether the music plays right now.</param>
/// <param name="Progress">The position in the current song.</param>
/// <param name="Track">The current song, if Spotify tells it (not e.g. for an advertisement).</param>
/// <param name="Device">The device that plays.</param>
/// <param name="ContextUri">The playlist, album or artist the song plays from, if any.</param>
public sealed record SpotifyPlayer(
    bool IsActive,
    bool IsPlaying,
    TimeSpan Progress,
    SpotifyTrack? Track,
    SpotifyDevice? Device,
    string? ContextUri)
{
    /// <summary>
    /// Nothing plays on any device of the account.
    /// </summary>
    public static SpotifyPlayer Inactive { get; } = new(false, false, TimeSpan.Zero, null, null, null);
}
