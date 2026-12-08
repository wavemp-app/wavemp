using WaveMP.Data.Queries;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Playlists.WantedTracks;

/// <summary>
/// The wanted songs without file for the admin: which profiles want them in which playlists, marking them as "will
/// not be added", and deciding on their possible matches in the library.
/// </summary>
public interface IWantedTrackService
{
    Task<Page<WantedTrackItem>> ListAsync(WantedTrackListQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// A wanted song; <c>null</c> if it does not exist (any more).
    /// </summary>
    Task<WantedTrackItem?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Marks the wanted song as "will not be added" or as wanted again. It stays in its playlists either way, and a
    /// file found later is still attached. Returns <c>null</c> if it does not exist.
    /// </summary>
    Task<WantedTrackItem?> SetDeclinedAsync(
        Guid id,
        bool declined,
        Guid userId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Confirms that a song of the library is the wanted song: its entries in all playlists refer to the song from now
    /// on, keeping their positions, and the wanted song is removed.
    /// </summary>
    Task<WantedTrackAttachStatus> AttachAsync(
        Guid id,
        Guid trackId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Dismisses a possible match; it is not offered again. Returns <c>false</c> if the pair is not known.
    /// </summary>
    Task<bool> DismissMatchAsync(Guid id, Guid trackId, CancellationToken cancellationToken = default);

    /// <summary>
    /// The number of open possible matches of each of the tracks of the library; tracks without any are left out.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, int>> CountMatchesAsync(
        IReadOnlyCollection<Guid> trackIds,
        CancellationToken cancellationToken = default);
}
