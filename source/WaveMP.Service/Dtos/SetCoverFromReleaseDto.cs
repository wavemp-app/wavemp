using System.ComponentModel.DataAnnotations;

namespace WaveMP.Service.Dtos;

/// <summary>
/// The release whose front cover becomes the picture of a song or album.
/// </summary>
public sealed class SetCoverFromReleaseDto
{
    /// <summary>
    /// The MusicBrainz id of the release (from SearchTrackPictureCandidates or SearchAlbumPictureCandidates).
    /// </summary>
    [Required]
    public Guid? ReleaseId { get; init; }
}
