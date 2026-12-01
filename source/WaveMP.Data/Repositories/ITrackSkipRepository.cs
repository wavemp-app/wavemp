using WaveMP.Data.Entities;

namespace WaveMP.Data.Repositories;

/// <summary>
/// The skips of the users (see <see cref="TrackSkip"/>). Nothing is tracked.
/// </summary>
public interface ITrackSkipRepository
{
    /// <summary>
    /// Adds a skip. Returns <c>false</c> (and adds nothing) if its track does not exist. A deletion of the user or the
    /// track at the same time waits until the skip is saved and then removes it as well.
    /// </summary>
    /// <exception cref="UserNotFoundException">The user of the skip does not exist.</exception>
    Task<bool> AddAsync(TrackSkip skip, CancellationToken cancellationToken = default);
}
