using System.Linq.Expressions;
using WaveMP.Data.Entities;

namespace WaveMP.Data.Queries;

/// <summary>
/// The "my music" of a user: the tracks the user rated, marked as favorite (also through the favorite album or one of
/// the favorite artists of the track or of its album) or added to one of the own playlists, minus every track with a
/// thumbs down of the user. The thumbs down wins over every other way, so such a track belongs to no list, count or
/// random selection of the "my music"; the own playlists keep it.
/// </summary>
internal static class MyMusicQueries
{
    /// <summary>
    /// Whether a track belongs to the "my music" of the user; for lists of tracks and for counts over the tracks of an
    /// album or artist.
    /// </summary>
    public static Expression<Func<Track, bool>> Contains(WaveMpDbContext dbContext, Guid userId)
    {
        // One EXISTS per kind, so each one can use its index; the thumbs down is a NOT EXISTS on its primary key
        // (user, track).
        return track =>
            (dbContext.TrackRatings.Any(rating => rating.UserId == userId && rating.TrackId == track.Id)
                || dbContext.Favorites.Any(favorite => favorite.UserId == userId && favorite.TrackId == track.Id)
                || (track.AlbumId != null
                    && dbContext.Favorites.Any(favorite =>
                        favorite.UserId == userId && favorite.AlbumId == track.AlbumId))
                || track.ArtistCredits.Any(credit => dbContext.Favorites.Any(favorite =>
                    favorite.UserId == userId && favorite.ArtistId == credit.ArtistId))
                || (track.Album != null
                    && track.Album.ArtistCredits.Any(credit => dbContext.Favorites.Any(favorite =>
                        favorite.UserId == userId && favorite.ArtistId == credit.ArtistId)))
                || dbContext.PlaylistEntries.Any(entry =>
                    entry.TrackId == track.Id && entry.Playlist!.UserId == userId))
            && !dbContext.TrackDislikes.Any(dislike => dislike.UserId == userId && dislike.TrackId == track.Id);
    }

    /// <summary>
    /// Only the tracks of the "my music" of the user.
    /// </summary>
    public static IQueryable<Track> Filter(IQueryable<Track> tracks, WaveMpDbContext dbContext, Guid userId)
    {
        return tracks.Where(Contains(dbContext, userId));
    }

    /// <summary>
    /// All tracks of the "my music" of the user.
    /// </summary>
    public static IQueryable<Track> Tracks(WaveMpDbContext dbContext, Guid userId)
    {
        return Filter(dbContext.Tracks, dbContext, userId);
    }

    /// <summary>
    /// The user a filter or sort key needs.
    /// </summary>
    public static Guid RequireUser(Guid? userId, string what)
    {
        return userId ?? throw new ArgumentException($"{what} needs a user.", nameof(userId));
    }
}
