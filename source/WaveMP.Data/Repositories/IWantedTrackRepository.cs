using WaveMP.Data.Entities;
using WaveMP.Data.Projections;
using WaveMP.Data.Queries;

namespace WaveMP.Data.Repositories;

/// <summary>
/// The wanted songs without file (see <see cref="WantedTrack"/>), their possible matches in the library and the songs
/// of the library they are compared with. Every change that creates, attaches or removes wanted songs holds one lock
/// for all of them, so an import never refers to a wanted song that is removed at the same time. Nothing is tracked.
/// </summary>
public interface IWantedTrackRepository
{
    /// <summary>
    /// All wanted songs that a playlist still wants, also those marked as "will not be added": the songs a new or
    /// changed song of the library is compared with.
    /// </summary>
    Task<IReadOnlyList<WantedTrackRow>> ListOpenAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// The wanted songs with one of the normalized titles, so an import finds a song another import wanted already.
    /// </summary>
    Task<IReadOnlyList<WantedTrackRow>> ListByTitleKeysAsync(
        IReadOnlyCollection<string> titleKeys,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The wanted songs with the ids; ids that do not exist are left out.
    /// </summary>
    Task<IReadOnlyList<WantedTrackRow>> ListByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The songs of the library with one of the normalized titles or with an artist of one of the normalized names:
    /// the songs an imported or wanted song may be.
    /// </summary>
    Task<IReadOnlyList<LibrarySongRow>> ListLibrarySongsAsync(
        IReadOnlyCollection<string> titleKeys,
        IReadOnlyCollection<string> artistKeys,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The audio and video files of tracks whose file name is one of the names, without regard to case, so an imported
    /// playlist that names files finds their songs.
    /// </summary>
    Task<IReadOnlyList<LibraryFileRow>> ListTrackFilesByNamesAsync(
        IReadOnlyCollection<string> fileNames,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The songs of the library with the ids; ids that do not exist are left out.
    /// </summary>
    Task<IReadOnlyList<LibrarySongRow>> ListLibrarySongsByIdsAsync(
        IReadOnlyCollection<Guid> trackIds,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// One page of the wanted songs of the admin with the playlists that want them and their possible matches.
    /// </summary>
    Task<Page<WantedTrackListItem>> ListAsync(
        WantedTrackListQuery query,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// A wanted song as in <see cref="ListAsync"/>; <c>null</c> if it does not exist.
    /// </summary>
    Task<WantedTrackListItem?> FindAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Marks the wanted song as "will not be added" (<paramref name="declinedAt"/> set) or as wanted again
    /// (<c>null</c>). Marking it again keeps the first time. Returns <c>false</c> if it does not exist.
    /// </summary>
    Task<bool> SetDeclinedAsync(
        Guid id,
        DateTimeOffset? declinedAt,
        Guid? userId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gives the entries of the wanted song to the track: every entry keeps its id, playlist, position and time and
    /// refers to the track; the playlists count as changed. Then the wanted song and its possible matches are removed.
    /// All in one transaction; nothing changes if the track or the wanted song does not exist.
    /// </summary>
    Task<WantedTrackAttachStatus> AttachAsync(
        Guid wantedTrackId,
        Guid trackId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Attaches every wanted song whose id a track of the library carries (a scan gave the track of its file the id of
    /// the wanted song) to that track, also after a scan that stopped before it attached them. Returns the number of
    /// wanted songs attached.
    /// </summary>
    Task<int> AttachTracksWithTheirIdsAsync(DateTimeOffset now, CancellationToken cancellationToken = default);

    /// <summary>
    /// Records possible matches; a pair that is known already (also a dismissed one) stays as it is. Returns the
    /// number of new pairs.
    /// </summary>
    Task<int> AddMatchesAsync(
        IReadOnlyList<WantedTrackMatchRow> matches,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Dismisses a possible match, so it is not offered again. Returns <c>false</c> if the pair is not known.
    /// </summary>
    Task<bool> DismissMatchAsync(
        Guid wantedTrackId,
        Guid trackId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The number of open possible matches of each of the tracks; tracks without any are left out.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, int>> CountMatchesOfTracksAsync(
        IReadOnlyCollection<Guid> trackIds,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Whether a track with the id exists, e.g. one a scan gave the id of a wanted song already.
    /// </summary>
    Task<bool> TrackExistsAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes the wanted songs that no playlist wants any more. Returns their number.
    /// </summary>
    Task<int> DeleteOrphansAsync(CancellationToken cancellationToken = default);
}
