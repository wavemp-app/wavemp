namespace WaveMP.Service.Dtos;

/// <summary>
/// A playlist of a profile that wants a song.
/// </summary>
public sealed class WantedTrackWishDto
{
    public required Guid UserId { get; init; }

    /// <summary>
    /// Name of the profile.
    /// </summary>
    public required string UserName { get; init; }

    public required Guid PlaylistId { get; init; }

    public required string PlaylistName { get; init; }

    /// <summary>
    /// When the song came into the playlist (the first time, if it is in it more than once).
    /// </summary>
    public required DateTimeOffset AddedAt { get; init; }
}
