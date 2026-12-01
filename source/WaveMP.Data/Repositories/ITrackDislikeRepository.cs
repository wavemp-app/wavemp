namespace WaveMP.Data.Repositories;

/// <summary>
/// The thumbs down of the users for tracks. A track is never a favorite and disliked by the same user at once: giving
/// the thumbs down removes the favorite of the track, and marking the track as favorite
/// (<see cref="IFavoriteRepository.AddAsync"/>) removes the thumbs down. Nothing is tracked.
/// </summary>
public interface ITrackDislikeRepository
{
    /// <summary>
    /// Gives the thumbs down of the user to the track and removes the favorite of the user for the track, in one
    /// transaction; a thumbs down given before keeps its time. Returns <c>false</c> if the track does not exist.
    /// </summary>
    /// <exception cref="UserNotFoundException">The user does not exist.</exception>
    Task<bool> AddAsync(Guid userId, Guid trackId, DateTimeOffset now, CancellationToken cancellationToken = default);

    /// <summary>
    /// Takes back the thumbs down of the user for the track, also if there is none. Returns <c>false</c> if the track
    /// does not exist.
    /// </summary>
    Task<bool> RemoveAsync(Guid userId, Guid trackId, CancellationToken cancellationToken = default);
}
