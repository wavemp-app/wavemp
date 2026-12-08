using System.ComponentModel.DataAnnotations;

namespace WaveMP.Service.Dtos;

/// <summary>
/// Confirms the song of the library that a wanted song is.
/// </summary>
public sealed class AttachWantedTrackDto
{
    /// <summary>
    /// Id of the track of the library.
    /// </summary>
    [Required]
    public required Guid TrackId { get; init; }
}
