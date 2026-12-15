namespace WaveMP.Service.Dtos;

/// <summary>
/// The profile gave a song the thumbs down (AddMyDislikedTrack), on this device or another one. A radio this device
/// plays skips the song at once if it plays now and the profile has the setting radio.skipDisliked on, and takes it out
/// of the songs it keeps waiting in any case.
/// </summary>
public sealed class TrackDislikedDto
{
    /// <summary>
    /// Id of the song.
    /// </summary>
    public required Guid TrackId { get; init; }
}
