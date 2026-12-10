namespace WaveMP.Service.Dtos;

/// <summary>
/// A profile that wants a song, with its playlists that want it.
/// </summary>
public sealed class WantedTrackProfileDto
{
    public required Guid UserId { get; init; }

    /// <summary>
    /// Name of the profile.
    /// </summary>
    public required string UserName { get; init; }

    /// <summary>
    /// Its playlists that want the song, each once, in the order of the wishes.
    /// </summary>
    public required IReadOnlyList<PlaylistReferenceDto> Playlists { get; init; }
}
