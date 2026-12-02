using WaveMP.Core.Library.Albums;
using WaveMP.Core.Library.Artists;
using WaveMP.Core.Library.Queries;
using WaveMP.Core.Library.Tracks;
using WaveMP.Data.Projections;
using WaveMP.Data.Queries;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Library.Groups;

/// <summary>
/// Reads what the groups need of every entry of the list in one query, in the order of the list, gives each entry its
/// group by <see cref="ListGroupings"/>, forms the runs in memory and reads the albums, artists and genres only for the
/// groups of the requested page.
/// </summary>
internal sealed class ListGroupService(
    ITrackRepository tracks,
    IAlbumRepository albums,
    IArtistRepository artists) : IListGroupService
{
    private static readonly IReadOnlyDictionary<Guid, ListItemGroup> _emptyItems =
        new Dictionary<Guid, ListItemGroup>();

    public async Task<Page<ListGroup>> ListTrackGroupsAsync(
        TrackListRequest request,
        CancellationToken cancellationToken = default)
    {
        TrackListQuery query = LibraryQueries.ToQuery(request, TrackSortField.AlbumArtist);
        if (!ListGroupings.IsGrouped(query.Sort))
        {
            return Empty(request.Offset, request.Limit);
        }

        IReadOnlyList<GroupKeyRow> keys = await tracks.ListGroupKeysAsync(query, cancellationToken);
        return await GroupsAsync(
            keys,
            row => ListGroupings.Track(query.Sort, row),
            request.Offset,
            request.Limit,
            cancellationToken);
    }

    public async Task<Page<ListGroup>> ListAlbumGroupsAsync(
        AlbumListRequest request,
        CancellationToken cancellationToken = default)
    {
        AlbumListQuery query = LibraryQueries.ToQuery(request);
        if (!ListGroupings.IsGrouped(query.Sort))
        {
            return Empty(request.Offset, request.Limit);
        }

        IReadOnlyList<GroupKeyRow> keys = await albums.ListGroupKeysAsync(query, cancellationToken);
        return await GroupsAsync(
            keys,
            row => ListGroupings.Album(query.Sort, row),
            request.Offset,
            request.Limit,
            cancellationToken);
    }

    public async Task<Page<ListGroup>> ListArtistGroupsAsync(
        ArtistListRequest request,
        CancellationToken cancellationToken = default)
    {
        ArtistListQuery query = LibraryQueries.ToQuery(request);
        if (!ListGroupings.IsGrouped(query.Sort))
        {
            return Empty(request.Offset, request.Limit);
        }

        IReadOnlyList<GroupKeyRow> keys = await artists.ListGroupKeysAsync(query, cancellationToken);
        return await GroupsAsync(
            keys,
            row => ListGroupings.Artist(query.Sort, row),
            request.Offset,
            request.Limit,
            cancellationToken);
    }

    public async Task<Page<ListGroup>> ListGenreGroupsAsync(
        GenreListRequest request,
        CancellationToken cancellationToken = default)
    {
        GenreListQuery query = LibraryQueries.ToQuery(request);
        if (!ListGroupings.IsGrouped(query.Sort))
        {
            return Empty(request.Offset, request.Limit);
        }

        IReadOnlyList<GroupKeyRow> keys = await tracks.ListGenreGroupKeysAsync(query, cancellationToken);
        return await GroupsAsync(
            keys,
            row => ListGroupings.Genre(query.Sort, row),
            request.Offset,
            request.Limit,
            cancellationToken);
    }

    public async Task<Page<ListGroup>> ListMoodGroupsAsync(
        MoodListRequest request,
        CancellationToken cancellationToken = default)
    {
        MoodListQuery query = LibraryQueries.ToQuery(request);
        if (!ListGroupings.IsGrouped(query.Sort))
        {
            return Empty(request.Offset, request.Limit);
        }

        IReadOnlyList<GroupKeyRow> keys = await tracks.ListMoodGroupKeysAsync(query, cancellationToken);
        return await GroupsAsync(
            keys,
            row => ListGroupings.Mood(query.Sort, row),
            request.Offset,
            request.Limit,
            cancellationToken);
    }

    public async Task<IReadOnlyDictionary<Guid, ListItemGroup>> GroupTracksAsync(
        TrackListRequest request,
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        TrackSortField sort = LibraryQueries.ToQuery(request, TrackSortField.AlbumArtist).Sort;
        if (!ListGroupings.IsGrouped(sort) || ids.Count == 0)
        {
            return _emptyItems;
        }

        IReadOnlyList<GroupKeyRow> keys = await tracks.ListGroupKeysAsync(sort, ids, cancellationToken);
        return await ItemGroupsAsync(keys, row => ListGroupings.Track(sort, row), cancellationToken);
    }

    public async Task<IReadOnlyDictionary<Guid, ListItemGroup>> GroupAlbumsAsync(
        AlbumListRequest request,
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        AlbumSortField sort = LibraryQueries.ToQuery(request).Sort;
        if (!ListGroupings.IsGrouped(sort) || ids.Count == 0)
        {
            return _emptyItems;
        }

        IReadOnlyList<GroupKeyRow> keys = await albums.ListGroupKeysAsync(sort, ids, cancellationToken);
        return await ItemGroupsAsync(keys, row => ListGroupings.Album(sort, row), cancellationToken);
    }

    public async Task<IReadOnlyDictionary<Guid, ListItemGroup>> GroupArtistsAsync(
        ArtistListRequest request,
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        ArtistSortField sort = LibraryQueries.ToQuery(request).Sort;
        if (!ListGroupings.IsGrouped(sort) || ids.Count == 0)
        {
            return _emptyItems;
        }

        IReadOnlyList<GroupKeyRow> keys = await artists.ListGroupKeysAsync(sort, ids, cancellationToken);
        return await ItemGroupsAsync(keys, row => ListGroupings.Artist(sort, row), cancellationToken);
    }

    public async Task<IReadOnlyDictionary<Guid, ListItemGroup>> GroupGenresAsync(
        GenreListRequest request,
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        GenreSortField sort = LibraryQueries.ToQuery(request).Sort;
        if (!ListGroupings.IsGrouped(sort) || ids.Count == 0)
        {
            return _emptyItems;
        }

        IReadOnlyList<GroupKeyRow> keys = await tracks.ListGenreGroupKeysAsync(ids, cancellationToken);
        return await ItemGroupsAsync(keys, row => ListGroupings.Genre(sort, row), cancellationToken);
    }

    public async Task<IReadOnlyDictionary<Guid, ListItemGroup>> GroupMoodsAsync(
        MoodListRequest request,
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        MoodSortField sort = LibraryQueries.ToQuery(request).Sort;
        if (!ListGroupings.IsGrouped(sort) || ids.Count == 0)
        {
            return _emptyItems;
        }

        IReadOnlyList<GroupKeyRow> keys = await tracks.ListMoodGroupKeysAsync(ids, cancellationToken);
        return await ItemGroupsAsync(keys, row => ListGroupings.Mood(sort, row), cancellationToken);
    }

    /// <summary>
    /// The runs of the entries of one group in the order of the list, one page of them with what they name.
    /// </summary>
    private async Task<Page<ListGroup>> GroupsAsync(
        IReadOnlyList<GroupKeyRow> rows,
        Func<GroupKeyRow, ListGroupKey?> groupOf,
        int offset,
        int limit,
        CancellationToken cancellationToken)
    {
        ListGroupKey[] keys = [.. rows.Select(row => groupOf(row)).OfType<ListGroupKey>()];
        IReadOnlyList<GroupRun<ListGroupKey>> runs = GroupRuns.Of(keys, key => key.Key);
        List<GroupRun<ListGroupKey>> page = [.. runs.Skip(offset).Take(limit)];
        IReadOnlyDictionary<string, ListItemGroup> described = await DescribeAsync(
            [.. page.Select(run => run.First)],
            cancellationToken);
        return new Page<ListGroup>(
            [.. page.Select(run => new ListGroup(described[run.First.Key], run.Position, run.Count))],
            offset,
            limit,
            runs.Count);
    }

    private async Task<IReadOnlyDictionary<Guid, ListItemGroup>> ItemGroupsAsync(
        IReadOnlyList<GroupKeyRow> rows,
        Func<GroupKeyRow, ListGroupKey?> groupOf,
        CancellationToken cancellationToken)
    {
        List<(Guid Id, ListGroupKey Key)> keyed = [.. rows
            .Select(row => (row.Id, Key: groupOf(row)))
            .Where(pair => pair.Key is not null)
            .Select(pair => (pair.Id, pair.Key!))];
        IReadOnlyDictionary<string, ListItemGroup> described = await DescribeAsync(
            [.. keyed.Select(pair => pair.Key)],
            cancellationToken);
        return keyed.ToDictionary(pair => pair.Id, pair => described[pair.Key.Key]);
    }

    /// <summary>
    /// The groups of the keys with the albums, artists and genres they name, by key. A group whose album, artist or
    /// genre is gone in the meantime stays a group of its own, as unknown.
    /// </summary>
    private async Task<IReadOnlyDictionary<string, ListItemGroup>> DescribeAsync(
        IReadOnlyList<ListGroupKey> keys,
        CancellationToken cancellationToken)
    {
        Dictionary<Guid, GroupAlbumRow> albumsById = await AlbumsAsync(
            keys.Select(key => key.AlbumId),
            cancellationToken);
        Dictionary<Guid, GroupArtistRow> artistsById = await ArtistsAsync(
            keys.Select(key => key.ArtistId),
            cancellationToken);
        Dictionary<Guid, GroupGenreRow> genresById = await GenresAsync(
            keys.Select(key => key.GenreId),
            cancellationToken);

        Dictionary<string, ListItemGroup> groups = new(StringComparer.Ordinal);
        foreach (ListGroupKey key in keys)
        {
            if (groups.ContainsKey(key.Key))
            {
                continue;
            }

            ListItemGroup group = new(key.Key, key.Kind, key.Letter, Year: key.Year);
            groups[key.Key] = key.Kind switch
            {
                ListGroupKind.Album => key.AlbumId is { } albumId
                    && albumsById.TryGetValue(albumId, out GroupAlbumRow? album)
                        ? group with { Album = album }
                        : group with { Kind = ListGroupKind.Unknown },
                ListGroupKind.Artist => key.ArtistId is { } artistId
                    && artistsById.TryGetValue(artistId, out GroupArtistRow? artist)
                        ? group with { Artist = artist }
                        : group with { Kind = ListGroupKind.Unknown },
                ListGroupKind.Genre => key.GenreId is { } genreId
                    && genresById.TryGetValue(genreId, out GroupGenreRow? genre)
                        ? group with { Genre = genre }
                        : group with { Kind = ListGroupKind.Unknown },
                _ => group,
            };
        }

        return groups;
    }

    private static Page<ListGroup> Empty(int offset, int limit)
    {
        return new Page<ListGroup>([], offset, limit, 0);
    }

    private async Task<Dictionary<Guid, GroupAlbumRow>> AlbumsAsync(
        IEnumerable<Guid?> ids,
        CancellationToken cancellationToken)
    {
        Guid[] distinct = [.. ids.OfType<Guid>().Distinct()];
        if (distinct.Length == 0)
        {
            return [];
        }

        IReadOnlyList<GroupAlbumRow> rows = await albums.ListGroupAlbumsAsync(distinct, cancellationToken);
        return rows.ToDictionary(row => row.Id);
    }

    private async Task<Dictionary<Guid, GroupArtistRow>> ArtistsAsync(
        IEnumerable<Guid?> ids,
        CancellationToken cancellationToken)
    {
        Guid[] distinct = [.. ids.OfType<Guid>().Distinct()];
        if (distinct.Length == 0)
        {
            return [];
        }

        IReadOnlyList<GroupArtistRow> rows = await artists.ListGroupArtistsAsync(distinct, cancellationToken);
        return rows.ToDictionary(row => row.Id);
    }

    private async Task<Dictionary<Guid, GroupGenreRow>> GenresAsync(
        IEnumerable<Guid?> ids,
        CancellationToken cancellationToken)
    {
        Guid[] distinct = [.. ids.OfType<Guid>().Distinct()];
        if (distinct.Length == 0)
        {
            return [];
        }

        IReadOnlyList<GroupGenreRow> rows = await tracks.ListGroupGenresAsync(distinct, cancellationToken);
        return rows.ToDictionary(row => row.Id);
    }
}
