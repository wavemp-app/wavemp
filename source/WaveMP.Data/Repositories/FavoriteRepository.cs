using Microsoft.EntityFrameworkCore;
using WaveMP.Data.Entities;
using WaveMP.Data.Extensions;
using WaveMP.Data.Projections;
using WaveMP.Data.Queries;

namespace WaveMP.Data.Repositories;

internal sealed class FavoriteRepository(WaveMpDbContext dbContext) : IFavoriteRepository
{
    public Task<FavoriteChangeStatus> AddAsync(
        Favorite favorite,
        CancellationToken cancellationToken = default)
    {
        Guid itemId = ItemIdOf(favorite);
        string type = favorite.Type.ToString();
        DateTimeOffset createdAt = favorite.CreatedAt.ToUniversalTime();
        return dbContext.InUserTransactionAsync(
            favorite.UserId,
            async token =>
            {
                // The lock keeps a scan from removing the target until the favorite is saved (for a track also a
                // thumbs down of the same track).
                if (!await LockTargetAsync(favorite.UserId, favorite.Type, itemId, token))
                {
                    return FavoriteChangeStatus.TargetNotFound;
                }

                // The unique indexes of user and target keep an existing favorite with its time.
                int added = await dbContext.Database.ExecuteSqlAsync(
                    $"""
                    INSERT INTO favorites (id, user_id, type, track_id, album_id, artist_id, created_at)
                    VALUES ({favorite.Id}, {favorite.UserId}, {type}, {favorite.TrackId}, {favorite.AlbumId},
                        {favorite.ArtistId}, {createdAt})
                    ON CONFLICT DO NOTHING
                    """,
                    token);

                // A favorite track is never disliked as well.
                if (favorite.Type == FavoriteType.Track)
                {
                    await dbContext.TrackDislikes
                        .Where(dislike => dislike.UserId == favorite.UserId && dislike.TrackId == itemId)
                        .ExecuteDeleteAsync(token);
                }

                return added > 0 ? FavoriteChangeStatus.Added : FavoriteChangeStatus.Existing;
            },
            cancellationToken);
    }

    public async Task<bool> RemoveAsync(
        Guid userId,
        FavoriteType type,
        Guid itemId,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Favorite> favorites = dbContext.Favorites.Where(favorite => favorite.UserId == userId);
        favorites = type switch
        {
            FavoriteType.Track => favorites.Where(favorite => favorite.TrackId == itemId),
            FavoriteType.Album => favorites.Where(favorite => favorite.AlbumId == itemId),
            FavoriteType.Artist => favorites.Where(favorite => favorite.ArtistId == itemId),
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown favorite type."),
        };

        return await favorites.ExecuteDeleteAsync(cancellationToken) > 0;
    }

    public Task<Page<FavoriteRow>> ListAsync(FavoriteListQuery query, CancellationToken cancellationToken = default)
    {
        IQueryable<Favorite> favorites = dbContext.Favorites.AsNoTracking()
            .Where(favorite => favorite.UserId == query.UserId);
        if (query.Type is { } type)
        {
            favorites = favorites.Where(favorite => favorite.Type == type);
        }

        if (query.SourceId is { } sourceId)
        {
            IQueryable<Track> tracks = dbContext.Tracks.Where(track => track.SourceId == sourceId);
            favorites = favorites.Where(favorite =>
                (favorite.TrackId != null && tracks.Any(track => track.Id == favorite.TrackId))
                || (favorite.AlbumId != null && tracks.Any(track => track.AlbumId == favorite.AlbumId))
                || (favorite.ArtistId != null && tracks.Any(track =>
                    track.ArtistCredits.Any(credit => credit.ArtistId == favorite.ArtistId)
                    || (track.Album != null
                        && track.Album.ArtistCredits.Any(credit => credit.ArtistId == favorite.ArtistId)))));
        }

        return favorites
            .OrderByDescending(favorite => favorite.CreatedAt)
            .ThenByDescending(favorite => favorite.Id)
            .Select(favorite => new FavoriteRow(
                favorite.Id,
                favorite.Type,
                favorite.TrackId ?? favorite.AlbumId ?? favorite.ArtistId ?? Guid.Empty,
                favorite.CreatedAt))
            .ToPageAsync(query.Offset, query.Limit, cancellationToken);
    }

    private Task<bool> LockTargetAsync(
        Guid userId,
        FavoriteType type,
        Guid itemId,
        CancellationToken cancellationToken)
    {
        return type switch
        {
            FavoriteType.Track => dbContext.LockTrackReactionAsync(userId, itemId, cancellationToken),
            FavoriteType.Album => dbContext.LockAlbumAsync(itemId, cancellationToken),
            FavoriteType.Artist => dbContext.LockArtistAsync(itemId, cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown favorite type."),
        };
    }

    /// <summary>
    /// The id of the type; the other ids must be empty, as the check constraint of the table requires.
    /// </summary>
    private static Guid ItemIdOf(Favorite favorite)
    {
        Guid? itemId = favorite.Type switch
        {
            FavoriteType.Track when favorite.AlbumId is null && favorite.ArtistId is null => favorite.TrackId,
            FavoriteType.Album when favorite.TrackId is null && favorite.ArtistId is null => favorite.AlbumId,
            FavoriteType.Artist when favorite.TrackId is null && favorite.AlbumId is null => favorite.ArtistId,
            _ => null,
        };
        return itemId ?? throw new ArgumentException("A favorite needs exactly the id of its type.", nameof(favorite));
    }
}
