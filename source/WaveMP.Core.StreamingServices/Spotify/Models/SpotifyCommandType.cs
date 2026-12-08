namespace WaveMP.Core.StreamingServices.Spotify.Models;

/// <summary>
/// A command for the playback at Spotify.
/// </summary>
public enum SpotifyCommandType
{
    /// <summary>
    /// Plays: without songs or context it continues where it was paused, otherwise it starts them.
    /// </summary>
    Play,

    Pause,

    Next,

    Previous,

    /// <summary>
    /// Jumps to a position in the current song.
    /// </summary>
    Seek,

    /// <summary>
    /// Changes the volume of the device that plays.
    /// </summary>
    Volume,

    /// <summary>
    /// Moves the playback to another device of the account.
    /// </summary>
    Transfer,
}
