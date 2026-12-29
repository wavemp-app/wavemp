using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;
using WaveMP.Data.Queries;
using WaveMP.Data.Texts;

namespace WaveMP.Data.Repositories;

internal sealed class AlbumRepository(WaveMpDbContext dbContext) : IAlbumRepository
{
    /// <summary>
    /// Weight of a match of the album artist against a match of the title in the relevance.
    /// </summary>
    private const double ArtistWeight = 0.9;

    public Task<Page<AlbumRow>> ListAsync(AlbumListQuery query, CancellationToken cancellationToken = default)
    {
        IQueryable<Album> albums = Filter(dbContext.Albums.AsNoTracking(), query);
        return Project(Sort(albums, query).ThenBy(album => album.Id), query.UserId, query.MyMusic)
            .ToPageAsync(query.Offset, query.Limit, cancellationToken);
    }

    public async Task<IReadOnlyList<GroupKeyRow>> ListGroupKeysAsync(
        AlbumListQuery query,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Album> albums = Filter(dbContext.Albums.AsNoTracking(), query);
        return await Sort(albums, query)
            .ThenBy(album => album.Id)
            .Select(GroupKeyOf(query.Sort))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<GroupKeyRow>> ListGroupKeysAsync(
        AlbumSortField sort,
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        Guid[] distinct = [.. ids.Distinct()];
        return await dbContext.Albums.AsNoTracking()
            .Where(album => distinct.Contains(album.Id))
            .Select(GroupKeyOf(sort))
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// The group key of an album in a list sorted by the key: the sort group of the title or of the album artist (see
    /// <see cref="LetterOf"/>), none for the keys that do not sort by a text.
    /// </summary>
    private static Expression<Func<Album, GroupKeyRow>> GroupKeyOf(AlbumSortField sort)
    {
        Expression<Func<Album, string?, GroupKeyRow>> row = (album, letter) => new GroupKeyRow(
            album.Id,
            album.Id,
            album.AlbumArtistId,
            null,
            album.Year,
            letter);
        Expression<Func<Album, string?>> none = _ => null;
        return row.Bind(LetterOf(sort) ?? none);
    }

    /// <summary>
    /// The sort group (see <see cref="SortGroups"/>) of the text a sort key sorts the albums by: the title or the
    /// album artist; <see cref="SortGroups.Other"/> for albums without album artist; <c>null</c> for the keys that do
    /// not sort by a text. The list sorts by it before the text, so every group stays together.
    /// </summary>
    private static Expression<Func<Album, string?>>? LetterOf(AlbumSortField sort)
    {
        return sort switch
        {
            AlbumSortField.Title => album => album.SortGroup,
            AlbumSortField.Artist => album => album.AlbumArtist!.SortGroup ?? SortGroups.Other,
            _ => null,
        };
    }

    public async Task<IReadOnlyList<GroupAlbumRow>> ListGroupAlbumsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        Guid[] distinct = [.. ids.Distinct()];
        return await dbContext.Albums.AsNoTracking()
            .Where(album => distinct.Contains(album.Id))
            .Select(album => new GroupAlbumRow(
                album.Id,
                album.Title,
                album.AlbumArtistId,
                album.AlbumArtist != null ? album.AlbumArtist.Name : null,
                album.IsCompilation,
                dbContext.Covers.Any(cover => cover.AlbumId == album.Id)
                || dbContext.OnlineCovers.Any(cover => cover.AlbumId == album.Id),
                album.ArtistCredits
                    .OrderBy(credit => credit.Position)
                    .Select(credit => new ArtistCreditRow(credit.ArtistId, credit.Artist!.Name, ArtistRole.Main))
                    .ToList()))
            .ToListAsync(cancellationToken);
    }

    public Task<AlbumRow?> FindAsync(Guid id, Guid? userId = null, CancellationToken cancellationToken = default)
    {
        return FindAsync(id, userId, false, cancellationToken);
    }

    public Task<AlbumRow?> FindAsync(
        Guid id,
        Guid? userId,
        bool myMusic,
        CancellationToken cancellationToken = default)
    {
        return Project(dbContext.Albums.AsNoTracking().Where(album => album.Id == id), userId, myMusic)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AlbumRow>> ListByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        Guid? userId = null,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        Guid[] distinct = [.. ids.Distinct()];
        return await Project(dbContext.Albums.AsNoTracking().Where(album => distinct.Contains(album.Id)), userId)
            .ToListAsync(cancellationToken);
    }

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return dbContext.Albums.AnyAsync(album => album.Id == id, cancellationToken);
    }

    private IQueryable<Album> Filter(IQueryable<Album> albums, AlbumListQuery query)
    {
        if (query.Search is { } search)
        {
            // By the title or by one of the album artists, each like the artist list finds it.
            var librarySearch = LibrarySearch.Of(search);
            IQueryable<Guid> artistIds = dbContext.Artists
                .Where(librarySearch.ArtistMatches())
                .Select(artist => artist.Id);
            Expression<Func<Album, bool>> byTitle = librarySearch.Matches<Album>(
                album => album.Title,
                album => album.SearchKey);
            albums = albums.Where(byTitle.OrElse(album =>
                album.ArtistCredits.Any(credit => artistIds.Contains(credit.ArtistId))));
        }

        if (query.ArtistId is { } artistId)
        {
            // As one of its album artists or of the artists of one of its tracks.
            albums = albums.Where(album =>
                album.ArtistCredits.Any(credit => credit.ArtistId == artistId)
                || album.Tracks.Any(track => track.ArtistCredits.Any(credit => credit.ArtistId == artistId)));
        }

        if (query.Genre is { } genre)
        {
            string? genreKey = NameKeys.Of(genre);
            albums = albums.Where(album => album.Tracks.Any(track =>
                track.Genre != null && track.Genre.NormalizedName == genreKey));
        }

        if (query.Year is { } year)
        {
            albums = albums.Where(album => album.Year == year);
        }

        if (query.SourceId is { } sourceId)
        {
            albums = albums.Where(album => album.Tracks.Any(track => track.SourceId == sourceId));
        }

        if (query.MyMusic)
        {
            IQueryable<Track> myTracks = MyMusicQueries.Tracks(
                dbContext,
                MyMusicQueries.RequireUser(query.UserId, "My music"));
            albums = albums.Where(album => myTracks.Any(track => track.AlbumId == album.Id));
        }

        return albums;
    }

    /// <summary>
    /// Sorts by the key in the direction; ties by title (ascending). The caller adds the id as last key. By title and
    /// by artist, the albums are sorted by the sort group of that text first (see <see cref="LetterOf"/>) and by artist
    /// then by its id, so each group stays together; albums without year come last.
    /// </summary>
    private static IOrderedQueryable<Album> Sort(IQueryable<Album> albums, AlbumListQuery query)
    {
        SortDirection direction = query.Direction;
        string? search = query.Search;
        return query.Sort switch
        {
            AlbumSortField.Title => albums
                .OrderByGroup(LetterOf(AlbumSortField.Title)!, direction)
                .ThenBy(album => album.NormalizedTitle, direction),
            AlbumSortField.Year => albums
                .OrderBy(album => album.Year == null)
                .ThenBy(album => album.Year, direction)
                .ThenBy(album => album.NormalizedTitle),
            AlbumSortField.FirstSeenAt => albums
                .OrderBy(album => album.FirstSeenAt, direction)
                .ThenBy(album => album.NormalizedTitle),
            AlbumSortField.Relevance when search is not null => albums
                .OrderBy(Relevance(LibrarySearch.Of(search)), direction)
                .ThenBy(album => album.NormalizedTitle),
            _ => albums
                .OrderByGroup(LetterOf(AlbumSortField.Artist)!, direction)
                .ThenBy(album => album.AlbumArtist!.NormalizedName, direction)
                .ThenBy(album => album.AlbumArtistId)
                .ThenBy(album => album.NormalizedTitle),
        };
    }

    /// <summary>
    /// The relevance of an album: the score of its title or, a little lower, of its first album artist.
    /// </summary>
    private static Expression<Func<Album, double>> Relevance(LibrarySearch search)
    {
        Expression<Func<Album, double>> artist = LibrarySearch.Apply<Album, Artist, double>(
            search.ArtistScore(),
            album => album.AlbumArtist!);
        return LibrarySearch.Best(
            search.Score<Album>(album => album.Title, album => album.SearchKey),
            (artist, ArtistWeight));
    }

    /// <summary>
    /// The genre of an album is the first genre of its tracks in the order of disc and track number, its duration the
    /// sum of the durations of its tracks. With <paramref name="myMusic"/>, genre, number of tracks and duration count
    /// only the tracks of the "my music" of the user, so no track with a thumbs down. Without a user, no album is a
    /// favorite.
    /// </summary>
    private IQueryable<AlbumRow> Project(IQueryable<Album> albums, Guid? userId, bool myMusic = false)
    {
        Guid user = userId ?? Guid.Empty;
        Expression<Func<Track, bool>> counted = myMusic
            ? MyMusicQueries.Contains(dbContext, MyMusicQueries.RequireUser(userId, "My music"))
            : _ => true;
        return albums.Select(album => new AlbumRow(
            album.Id,
            album.Title,
            album.AlbumArtistId,
            album.AlbumArtist != null ? album.AlbumArtist.Name : null,
            album.IsCompilation,
            album.Year,
            album.Tracks
                .AsQueryable()
                .Where(counted)
                .Where(track => track.Genre != null)
                .OrderBy(track => track.DiscNumber)
                .ThenBy(track => track.TrackNumber)
                .ThenBy(track => track.Id)
                .Select(track => track.Genre!.Name)
                .FirstOrDefault(),
            album.Tracks.AsQueryable().Count(counted),
            album.Tracks
                .AsQueryable()
                .Where(counted)
                .Sum(track => track.Duration.HasValue ? track.Duration.Value.TotalMilliseconds : 0),
            dbContext.Covers.Any(cover => cover.AlbumId == album.Id)
            || dbContext.OnlineCovers.Any(cover => cover.AlbumId == album.Id),
            album.FirstSeenAt,
            dbContext.Favorites.Any(favorite => favorite.UserId == user && favorite.AlbumId == album.Id),
            album.ArtistCredits
                .OrderBy(credit => credit.Position)
                .Select(credit => new ArtistCreditRow(credit.ArtistId, credit.Artist!.Name, ArtistRole.Main))
                .ToList()));
    }
}
