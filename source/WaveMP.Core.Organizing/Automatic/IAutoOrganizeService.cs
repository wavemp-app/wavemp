using WaveMP.Data.Entities;
using WaveMP.Data.Queries;

namespace WaveMP.Core.Organizing.Automatic;

/// <summary>
/// The queue of automatic organizing: while the setting <see cref="Settings.Groups.OrganizingSettings.AutomaticOrganizing"/>
/// is on, changes made in WaveMP queue the songs they touch, and the worker moves their files to the place of the
/// layout template once the delay after the last change is over and nothing plays, streams or transcodes them. While
/// the setting is off, nothing is queued and nothing moves; songs queued before stay until it is on again or an admin
/// clears the queue.
/// </summary>
public interface IAutoOrganizeService
{
    /// <summary>
    /// Queues the songs after a change, or moves their time on if they are queued already. Does nothing while
    /// automatic organizing is off. Returns the number of queued songs.
    /// </summary>
    Task<int> EnqueueAsync(
        IReadOnlyCollection<Guid> trackIds,
        AutoOrganizeTrigger trigger,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Queues every song of an album, like <see cref="EnqueueAsync"/>.
    /// </summary>
    Task<int> EnqueueAlbumAsync(
        Guid albumId,
        AutoOrganizeTrigger trigger,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// One page of the queue, the next due first, each song with why it waits.
    /// </summary>
    Task<Page<AutoOrganizeQueueItem>> ListAsync(int offset, int limit, CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes every song from the queue; nothing moves. Returns their number.
    /// </summary>
    Task<int> ClearAsync(CancellationToken cancellationToken = default);
}
