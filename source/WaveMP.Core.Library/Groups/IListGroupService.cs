using WaveMP.Core.Library.Albums;
using WaveMP.Core.Library.Artists;
using WaveMP.Core.Library.Tracks;
using WaveMP.Data.Queries;

namespace WaveMP.Core.Library.Groups;

/// <summary>
/// The groups of the lists of tracks, albums, artists, genres and moods (see <see cref="ListGroupings"/> for the rule),
/// so a client can show the groups of a list and jump to every group of a long list without loading the whole list,
/// and never forms a group itself. The groups follow the same filters, defaults and sort order as the list of the
/// request; offset and limit of the request page the groups, not the entries. The entries of one group are always
/// consecutive, so every group appears once. A list sorted by a key without groups has none (an empty page).
/// </summary>
public interface IListGroupService
{
    Task<Page<ListGroup>> ListTrackGroupsAsync(
        TrackListRequest request,
        CancellationToken cancellationToken = default);

    Task<Page<ListGroup>> ListAlbumGroupsAsync(
        AlbumListRequest request,
        CancellationToken cancellationToken = default);

    Task<Page<ListGroup>> ListArtistGroupsAsync(
        ArtistListRequest request,
        CancellationToken cancellationToken = default);

    Task<Page<ListGroup>> ListGenreGroupsAsync(
        GenreListRequest request,
        CancellationToken cancellationToken = default);

    Task<Page<ListGroup>> ListMoodGroupsAsync(
        MoodListRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The groups of the tracks with these ids in the track list of the request (sort order and defaults), by track
    /// id; empty if the list has no groups. Gives the entries of a page of the list their groups.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, ListItemGroup>> GroupTracksAsync(
        TrackListRequest request,
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The groups of the albums with these ids in the album list of the request, by album id.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, ListItemGroup>> GroupAlbumsAsync(
        AlbumListRequest request,
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The groups of the artists with these ids in the artist list of the request, by artist id.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, ListItemGroup>> GroupArtistsAsync(
        ArtistListRequest request,
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The groups of the genres with these ids in the genre list of the request, by genre id.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, ListItemGroup>> GroupGenresAsync(
        GenreListRequest request,
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The groups of the moods with these ids in the mood list of the request, by mood id.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, ListItemGroup>> GroupMoodsAsync(
        MoodListRequest request,
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default);
}
