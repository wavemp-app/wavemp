using System.ComponentModel.DataAnnotations;

namespace WaveMP.Service.Dtos;

/// <summary>
/// A command for the playback at Spotify, with the values its type needs.
/// </summary>
public sealed class SpotifyCommandDto
{
    /// <summary>
    /// Spotify URI of a song or episode.
    /// </summary>
    public const string TrackUriPattern = "^spotify:(track|episode):[A-Za-z0-9]{1,64}$";

    /// <summary>
    /// Spotify URI of a playlist, album or artist.
    /// </summary>
    public const string ContextUriPattern = "^spotify:(playlist|album|artist|show):[A-Za-z0-9]{1,64}$";

    /// <summary>
    /// ID of a Spotify device.
    /// </summary>
    public const string DeviceIdPattern = "^[A-Za-z0-9_-]{1,128}$";

    [Required]
    public required SpotifyCommandTypeDto? Type { get; init; }

    /// <summary>
    /// The device the command is for; without it the active device. Required with <c>Transfer</c>.
    /// </summary>
    [RegularExpression(DeviceIdPattern)]
    public string? DeviceId { get; init; }

    /// <summary>
    /// With <c>Seek</c> (required): the position to jump to.
    /// </summary>
    [Range(0, 24L * 60 * 60 * 1000)]
    public long? PositionMilliseconds { get; init; }

    /// <summary>
    /// With <c>Volume</c> (required): the volume from 0 to 100.
    /// </summary>
    [Range(0, 100)]
    public int? VolumePercent { get; init; }

    /// <summary>
    /// With <c>Play</c>: the playlist, album or artist to play.
    /// </summary>
    [RegularExpression(ContextUriPattern)]
    public string? ContextUri { get; init; }

    /// <summary>
    /// With <c>Play</c> and without <c>contextUri</c>: the songs to play, at most 100.
    /// </summary>
    [MaxLength(100)]
    public IReadOnlyList<string>? TrackUris { get; init; }

    /// <summary>
    /// With <c>Play</c>: the song of the context or of <c>trackUris</c> to start with.
    /// </summary>
    [RegularExpression(TrackUriPattern)]
    public string? OffsetUri { get; init; }

    /// <summary>
    /// With <c>Transfer</c>: whether the device starts to play; otherwise it keeps the state.
    /// </summary>
    public bool? Play { get; init; }
}
