namespace WaveMP.Core.StreamingServices.Spotify.Models;

/// <summary>
/// A command for the playback at Spotify, with the values its type needs.
/// </summary>
/// <param name="Type">The command.</param>
/// <param name="DeviceId">The device it is for; without it the active device.</param>
/// <param name="Position">With <see cref="SpotifyCommandType.Seek"/>: the position to jump to.</param>
/// <param name="VolumePercent">With <see cref="SpotifyCommandType.Volume"/>: the volume from 0 to 100.</param>
/// <param name="ContextUri">With <see cref="SpotifyCommandType.Play"/>: the playlist, album or artist to play.</param>
/// <param name="TrackUris">With <see cref="SpotifyCommandType.Play"/>: the songs to play instead of a context.</param>
/// <param name="OffsetUri">With <see cref="SpotifyCommandType.Play"/>: the song of the context or of the songs to
/// start with.</param>
/// <param name="Play">With <see cref="SpotifyCommandType.Transfer"/>: whether the new device starts to play.</param>
public sealed record SpotifyCommand(
    SpotifyCommandType Type,
    string? DeviceId = null,
    TimeSpan? Position = null,
    int? VolumePercent = null,
    string? ContextUri = null,
    IReadOnlyList<string>? TrackUris = null,
    string? OffsetUri = null,
    bool Play = false);
