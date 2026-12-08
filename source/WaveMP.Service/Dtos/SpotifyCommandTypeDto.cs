using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// A command for the playback at Spotify.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<SpotifyCommandTypeDto>))]
public enum SpotifyCommandTypeDto
{
    /// <summary>
    /// Plays: without <c>contextUri</c> and <c>trackUris</c> it continues where it was paused; otherwise it starts the
    /// context or the songs, from <c>offsetUri</c> if given.
    /// </summary>
    Play,

    Pause,

    Next,

    Previous,

    /// <summary>
    /// Jumps to <c>positionMilliseconds</c> in the current song.
    /// </summary>
    Seek,

    /// <summary>
    /// Sets the volume of the device that plays to <c>volumePercent</c>.
    /// </summary>
    Volume,

    /// <summary>
    /// Moves the playback to the device <c>deviceId</c>; it starts to play if <c>play</c> is true.
    /// </summary>
    Transfer,
}
