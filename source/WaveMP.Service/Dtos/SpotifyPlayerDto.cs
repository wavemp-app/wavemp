namespace WaveMP.Service.Dtos;

/// <summary>
/// What plays at Spotify for the account. Clients ask again every few seconds while they show it; between two answers
/// they may move the position on themselves while it plays.
/// </summary>
public sealed class SpotifyPlayerDto
{
    /// <summary>
    /// Whether a device plays or is paused; false when nothing plays on any device, and then the rest is empty.
    /// </summary>
    public required bool IsActive { get; init; }

    public required bool IsPlaying { get; init; }

    /// <summary>
    /// The position in the current song.
    /// </summary>
    public required long PositionMilliseconds { get; init; }

    /// <summary>
    /// The current song; null e.g. during an advertisement.
    /// </summary>
    public SpotifyTrackDto? Track { get; init; }

    /// <summary>
    /// The device that plays.
    /// </summary>
    public SpotifyDeviceDto? Device { get; init; }

    /// <summary>
    /// The Spotify URI of the playlist, album or artist the song plays from, if any.
    /// </summary>
    public string? ContextUri { get; init; }
}
