namespace WaveMP.Core.Collection.Dislikes;

/// <summary>
/// The thumbs down of the profiles for songs. A song with the thumbs down of a profile is never chosen by a random
/// selection for it; explicit playback still plays it. The thumbs down and the favorite of a song exclude each other.
/// The thumbs down is private to the profile.
/// </summary>
public interface IDislikeService
{
    /// <summary>
    /// Gives the song the thumbs down of the profile and removes its favorite (heart). Giving it again keeps the first
    /// time.
    /// </summary>
    Task<DislikeStatus> AddAsync(Guid userId, Guid trackId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Takes back the thumbs down of the profile; nothing happens if there is none.
    /// </summary>
    Task<DislikeStatus> RemoveAsync(Guid userId, Guid trackId, CancellationToken cancellationToken = default);
}
