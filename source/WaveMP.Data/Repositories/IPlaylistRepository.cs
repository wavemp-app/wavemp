using WaveMP.Data.Entities;
using WaveMP.Data.Projections;
using WaveMP.Data.Queries;

namespace WaveMP.Data.Repositories;

/// <summary>
/// The playlists of the users and their entries. Every access names the user; playlists of other users are not found.
/// Changes of the entries lock the playlist, so parallel changes of the same playlist run one after the other.
/// Nothing is tracked.
/// </summary>
public interface IPlaylistRepository
{
    Task<Page<PlaylistRow>> ListAsync(PlaylistListQuery query, CancellationToken cancellationToken = default);

    Task<PlaylistRow?> FindAsync(Guid userId, Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates a playlist with its first entries in the given order. The tracks are locked until the playlist is
    /// created; a deletion of one of them (e.g. by a scan) that is under way waits for its end or is reported as
    /// <see cref="PlaylistEntryChangeStatus.TrackNotFound"/>.
    /// </summary>
    /// <returns><see cref="PlaylistEntryChangeStatus.Done"/>, or
    /// <see cref="PlaylistEntryChangeStatus.TrackNotFound"/> if a track does not exist (nothing is created).</returns>
    /// <exception cref="UserNotFoundException">The user of the playlist does not exist.</exception>
    Task<PlaylistEntryChange> CreateAsync(
        Playlist playlist,
        IReadOnlyList<Guid> trackIds,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates imported playlists with their entries in the given order: tracks of the library and wanted songs without
    /// file, of which <paramref name="newWantedTracks"/> are created with them. Holds the lock of the wanted songs
    /// (see <see cref="IWantedTrackRepository"/>) and locks the tracks, so neither a wanted song nor a track it
    /// refers to is removed meanwhile. An import with <see cref="PlaylistImport.Replaces"/> updates the playlist an
    /// earlier import of the same source created instead: its name, and its entries in the new order, where entries
    /// of the same track or wanted song keep their id and the time they were added. All or nothing.
    /// </summary>
    /// <returns><see cref="PlaylistEntryChangeStatus.Done"/>; <see cref="PlaylistEntryChangeStatus.TrackNotFound"/>
    /// if a track or an existing wanted song does not exist any more;
    /// <see cref="PlaylistEntryChangeStatus.PlaylistNotFound"/> if a playlist to update is gone, or a playlist of the
    /// same source was created in the meantime (nothing is created or changed).</returns>
    /// <exception cref="UserNotFoundException">The user of a playlist does not exist.</exception>
    Task<PlaylistEntryChange> CreateImportedAsync(
        IReadOnlyList<PlaylistImport> playlists,
        IReadOnlyList<WantedTrack> newWantedTracks,
        CancellationToken cancellationToken = default);

    Task<bool> RenameAsync(
        Guid userId,
        Guid id,
        string name,
        string normalizedName,
        DateTimeOffset now,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(Guid userId, Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Records that the own cover was uploaded (<paramref name="coverUpdatedAt"/>) or removed (<c>null</c>).
    /// </summary>
    Task<bool> SetCoverAsync(
        Guid userId,
        Guid id,
        DateTimeOffset? coverUpdatedAt,
        DateTimeOffset now,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// One page of the entries of a playlist in its order, or <c>null</c> if the playlist does not exist.
    /// </summary>
    Task<Page<PlaylistEntryRow>?> ListEntriesAsync(
        PlaylistEntryListQuery query,
        CancellationToken cancellationToken = default);

    Task<PlaylistEntryRow?> FindEntryAsync(
        Guid userId,
        Guid playlistId,
        Guid entryId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Adds the tracks in the given order at <paramref name="position"/> (at the end if <c>null</c>); the entries from
    /// there on move back. The tracks are locked like in <see cref="CreateAsync"/>; a track that does not exist (also
    /// one deleted during the change) is reported as <see cref="PlaylistEntryChangeStatus.TrackNotFound"/> and nothing
    /// is added.
    /// </summary>
    Task<PlaylistEntryChange> AddEntriesAsync(
        Guid userId,
        Guid playlistId,
        IReadOnlyList<Guid> trackIds,
        int? position,
        int maxEntries,
        DateTimeOffset now,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Moves an entry to <paramref name="position"/>; the entries in between move by one.
    /// </summary>
    Task<PlaylistEntryChange> MoveEntryAsync(
        Guid userId,
        Guid playlistId,
        Guid entryId,
        int position,
        DateTimeOffset now,
        CancellationToken cancellationToken = default);

    Task<PlaylistEntryChange> RemoveEntryAsync(
        Guid userId,
        Guid playlistId,
        Guid entryId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The first <paramref name="entriesPerPlaylist"/> entries of each playlist in their order, with whether their
    /// track has a cover.
    /// </summary>
    Task<IReadOnlyList<PlaylistCoverCandidateRow>> ListCoverCandidatesAsync(
        IReadOnlyCollection<Guid> playlistIds,
        int entriesPerPlaylist,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The ids among <paramref name="ids"/> whose playlist exists, of any user.
    /// </summary>
    Task<IReadOnlySet<Guid>> ListExistingIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The playlists of the user that imports of the playlists <paramref name="sourceIds"/> of the service created.
    /// </summary>
    Task<IReadOnlyList<LinkedPlaylistRow>> ListLinkedAsync(
        Guid userId,
        PlaylistSource source,
        IReadOnlyCollection<string> sourceIds,
        CancellationToken cancellationToken = default);
}
