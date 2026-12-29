using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using WaveMP.Data.Entities;
using WaveMP.Data.Projections;
using WaveMP.Data.Queries;

namespace WaveMP.Data.Repositories;

internal sealed class ArtistRepository(WaveMpDbContext dbContext) : IArtistRepository
{
    public async Task<Page<ArtistRow>> ListAsync(
        ArtistListQuery query,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Artist> artists = Filter(dbContext.Artists.AsNoTracking(), query);
        return await Project(Sort(artists, query).ThenBy(artist => artist.Id), query.UserId, query.MyMusic)
            .ToPageAsync(query.Offset, query.Limit, cancellationToken);
    }

    public async Task<IReadOnlyList<GroupKeyRow>> ListGroupKeysAsync(
        ArtistListQuery query,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Artist> artists = Filter(dbContext.Artists.AsNoTracking(), query);
        return await Sort(artists, query)
            .ThenBy(artist => artist.Id)
            .Select(GroupKeyOf(query.Sort))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<GroupKeyRow>> ListGroupKeysAsync(
        ArtistSortField sort,
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        Guid[] distinct = [.. ids.Distinct()];
        return await dbContext.Artists.AsNoTracking()
            .Where(artist => distinct.Contains(artist.Id))
            .Select(GroupKeyOf(sort))
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// The group key of an artist in a list sorted by the key: the sort group of its name for
    /// <see cref="ArtistSortField.Name"/>, none for the other keys.
    /// </summary>
    private static Expression<Func<Artist, GroupKeyRow>> GroupKeyOf(ArtistSortField sort)
    {
        return sort == ArtistSortField.Name
            ? artist => new GroupKeyRow(artist.Id, null, artist.Id, null, null, artist.SortGroup)
            : artist => new GroupKeyRow(artist.Id, null, artist.Id, null, null, null);
    }

    public async Task<IReadOnlyList<GroupArtistRow>> ListGroupArtistsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        Guid[] distinct = [.. ids.Distinct()];
        return await dbContext.Artists.AsNoTracking()
            .Where(artist => distinct.Contains(artist.Id))
            .Select(artist => new GroupArtistRow(artist.Id, artist.Name))
            .ToListAsync(cancellationToken);
    }

    public Task<ArtistRow?> FindAsync(
        Guid id,
        Guid? userId = null,
        CancellationToken cancellationToken = default)
    {
        return FindAsync(id, userId, false, cancellationToken);
    }

    public async Task<ArtistRow?> FindAsync(
        Guid id,
        Guid? userId,
        bool myMusic,
        CancellationToken cancellationToken = default)
    {
        return await Project(dbContext.Artists.AsNoTracking().Where(artist => artist.Id == id), userId, myMusic)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ArtistRow>> ListByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        Guid? userId = null,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        Guid[] distinct = [.. ids.Distinct()];
        return await Project(
                dbContext.Artists.AsNoTracking().Where(artist => distinct.Contains(artist.Id)),
                userId)
            .ToListAsync(cancellationToken);
    }

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return dbContext.Artists.AnyAsync(artist => artist.Id == id, cancellationToken);
    }

    private IQueryable<Artist> Filter(IQueryable<Artist> artists, ArtistListQuery query)
    {
        if (query.Search is { } search)
        {
            // Also by the search key and the aliases, so "kflay", "Beyonce" or "pink" find "K.Flay", "Beyoncé"
            // and "P!nk".
            artists = artists.Where(LibrarySearch.Of(search).ArtistMatches());
        }

        if (query.SourceId is { } sourceId)
        {
            IQueryable<Guid> sourceArtists = ArtistIdsOf(dbContext.Tracks.Where(track => track.SourceId == sourceId));
            artists = artists.Where(artist => sourceArtists.Contains(artist.Id));
        }

        if (query.MyMusic)
        {
            // Like the artist filter of the track list: as artist of the track or of its album.
            IQueryable<Track> myTracks = MyMusicQueries.Tracks(
                dbContext,
                MyMusicQueries.RequireUser(query.UserId, "My music"));
            IQueryable<Guid> myArtists = ArtistIdsOf(myTracks);
            artists = artists.Where(artist => myArtists.Contains(artist.Id));
        }

        return artists;
    }

    /// <summary>
    /// The ids of the artists of the tracks or of their albums. Not correlated with the artist, so the database forms
    /// the set once instead of searching the tracks again for every artist of the list.
    /// </summary>
    private IQueryable<Guid> ArtistIdsOf(IQueryable<Track> tracks)
    {
        return dbContext.TrackArtistCredits
            .Where(credit => tracks.Any(track => track.Id == credit.TrackId))
            .Select(credit => credit.ArtistId)
            .Union(dbContext.AlbumArtistCredits
                .Where(credit => tracks.Any(track => track.AlbumId == credit.AlbumId))
                .Select(credit => credit.ArtistId));
    }

    /// <summary>
    /// Sorts by the key in the direction; ties by name (ascending). The caller adds the id as last key. By name, the
    /// artists are sorted by their sort group first (see <see cref="Texts.SortGroups"/>), so each letter stays
    /// together.
    /// </summary>
    private static IOrderedQueryable<Artist> Sort(IQueryable<Artist> artists, ArtistListQuery query)
    {
        string? search = query.Search;
        return query.Sort switch
        {
            ArtistSortField.FirstSeenAt => artists
                .OrderBy(artist => artist.FirstSeenAt, query.Direction)
                .ThenBy(artist => artist.NormalizedName),
            ArtistSortField.Relevance when search is not null => artists
                .OrderBy(LibrarySearch.Of(search).ArtistScore(), query.Direction)
                .ThenBy(artist => artist.NormalizedName),
            _ => artists
                .OrderByGroup(artist => artist.SortGroup, query.Direction)
                .ThenBy(artist => artist.NormalizedName, query.Direction),
        };
    }

    /// <summary>
    /// Albums count with the artist as one of their album artists or with tracks of the artist, tracks with the artist
    /// as one of their artists or on albums of the artist, like the artist filters of the album and track lists.
    /// Without a user, no artist is a favorite. Both counts start from the credits of the artist (index on the artist)
    /// and count the union of both ways, so a count reads only the rows of the artist instead of every album or track.
    /// With <paramref name="myMusic"/>, they count only the albums with tracks of the "my music" of the user and only
    /// the tracks of the "my music" (so no track with a thumbs down), like the album and track lists of the artist in
    /// the "my music".
    /// </summary>
    private IQueryable<ArtistRow> Project(IQueryable<Artist> artists, Guid? userId, bool myMusic = false)
    {
        Guid user = userId ?? Guid.Empty;
        Expression<Func<Guid, bool>> countedAlbum = _ => true;
        Expression<Func<Guid, bool>> countedTrack = _ => true;
        if (myMusic)
        {
            IQueryable<Track> myTracks = MyMusicQueries.Tracks(
                dbContext,
                MyMusicQueries.RequireUser(userId, "My music"));
            countedAlbum = albumId => myTracks.Any(track => track.AlbumId == albumId);
            countedTrack = trackId => myTracks.Any(track => track.Id == trackId);
        }

        return artists.Select(artist => new ArtistRow(
            artist.Id,
            artist.Name,
            dbContext.AlbumArtistCredits
                .Where(credit => credit.ArtistId == artist.Id)
                .Select(credit => credit.AlbumId)
                .Union(dbContext.TrackArtistCredits
                    .Where(credit => credit.ArtistId == artist.Id && credit.Track!.AlbumId != null)
                    .Select(credit => credit.Track!.AlbumId!.Value))
                .Count(countedAlbum),
            dbContext.TrackArtistCredits
                .Where(credit => credit.ArtistId == artist.Id)
                .Select(credit => credit.TrackId)
                .Union(dbContext.AlbumArtistCredits
                    .Where(credit => credit.ArtistId == artist.Id)
                    .SelectMany(credit => credit.Album!.Tracks)
                    .Select(track => track.Id))
                .Count(countedTrack),
            artist.FirstSeenAt,
            dbContext.Favorites.Any(favorite => favorite.UserId == user && favorite.ArtistId == artist.Id),
            new ArtistPictureRow(
                artist.LocalPictureFileId,
                artist.LocalPictureFile != null ? artist.LocalPictureFile.ModifiedAt : null,
                artist.Pictures
                    .Where(picture => picture.Kind == ArtistPictureKind.Uploaded)
                    .Select(picture => (Guid?)picture.Id)
                    .FirstOrDefault(),
                artist.Pictures
                    .Where(picture => picture.Kind == ArtistPictureKind.Online && picture.Provider != null)
                    .Select(picture => new ArtistOnlinePictureRow(
                        picture.Id,
                        picture.Provider!.Value,
                        picture.Author,
                        picture.License,
                        picture.LicenseUrl,
                        picture.SourceUrl))
                    .FirstOrDefault(),
                artist.MusicBrainzArtistId)));
    }
}
