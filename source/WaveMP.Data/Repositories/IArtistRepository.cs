using WaveMP.Data.Projections;
using WaveMP.Data.Queries;

namespace WaveMP.Data.Repositories;

/// <summary>
/// Reads the artists of the library. Nothing is tracked. Every artist comes with its pictures
/// (<see cref="ArtistRow.Picture"/>).
/// </summary>
public interface IArtistRepository
{
    /// <summary>
    /// Lists the artists sorted and filtered as requested; ties are sorted by id.
    /// </summary>
    Task<Page<ArtistRow>> ListAsync(ArtistListQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// What the groups of the artist list need of every artist of <see cref="ListAsync"/> with the same filters and
    /// sort order, without paging (offset and limit of the query do not apply): the artist and the sort group of its
    /// name for <see cref="ArtistSortField.Name"/> (none for the other keys). The list sorts by this sort group first,
    /// so each group of entries stays together.
    /// </summary>
    Task<IReadOnlyList<GroupKeyRow>> ListGroupKeysAsync(
        ArtistListQuery query,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The same as <see cref="ListGroupKeysAsync(ArtistListQuery, CancellationToken)"/> for the artists with these
    /// ids in a list sorted by the key, in no particular order; ids of missing artists are left out.
    /// </summary>
    Task<IReadOnlyList<GroupKeyRow>> ListGroupKeysAsync(
        ArtistSortField sort,
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// What the groups of a list show of the artists with these ids, in no particular order; ids of missing artists
    /// are left out.
    /// </summary>
    Task<IReadOnlyList<GroupArtistRow>> ListGroupArtistsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The artist with the favorite of <paramref name="userId"/>.
    /// </summary>
    Task<ArtistRow?> FindAsync(Guid id, Guid? userId = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// The artist with the favorite of <paramref name="userId"/>; with <paramref name="myMusic"/>, its numbers of
    /// albums and tracks count only the albums with tracks of the "my music" of the user and only the tracks of the
    /// "my music" (needs <paramref name="userId"/>).
    /// </summary>
    Task<ArtistRow?> FindAsync(
        Guid id,
        Guid? userId,
        bool myMusic,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The artists with these ids, in no particular order, with the favorites of <paramref name="userId"/>; ids of
    /// missing artists are left out.
    /// </summary>
    Task<IReadOnlyList<ArtistRow>> ListByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        Guid? userId = null,
        CancellationToken cancellationToken = default);

    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default);
}
