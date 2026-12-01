using Microsoft.EntityFrameworkCore;
using WaveMP.Data.Entities;

namespace WaveMP.Data.Queries;

/// <summary>
/// The rules of every random selection of songs for a profile (shuffle all songs, autoplay, the random songs of
/// Subsonic clients and every other choice the app makes by itself): a song with the thumbs down of the profile is
/// never chosen; the stars of the profile weigh the choice. Explicit playback (an album, a playlist, an artist or a
/// single song, also shuffled) does not use these rules and plays every song.
/// </summary>
public static class RandomSelection
{
    /// <summary>
    /// Weight of a song without rating or with 3 stars.
    /// </summary>
    public const double NeutralWeight = 1.0;

    /// <summary>
    /// Weight of a song with 1 star: chosen a quarter as often as a neutral song.
    /// </summary>
    public const double OneStarWeight = 0.25;

    /// <summary>
    /// Weight of a song with 2 stars: chosen half as often as a neutral song.
    /// </summary>
    public const double TwoStarsWeight = 0.5;

    /// <summary>
    /// Weight of a song with 4 stars: chosen one and a half times as often as a neutral song.
    /// </summary>
    public const double FourStarsWeight = 1.5;

    /// <summary>
    /// Weight of a song with 5 stars: chosen twice as often as a neutral song.
    /// </summary>
    public const double FiveStarsWeight = 2.0;

    /// <summary>
    /// Factor of a favorite song (heart) on the weight of its stars.
    /// </summary>
    public const double FavoriteFactor = 1.5;

    /// <summary>
    /// The weight of a song for the profile: its stars (0 for no rating) and its favorite. A song with the thumbs down
    /// is never chosen and has no weight; it is left out before.
    /// </summary>
    public static double WeightOf(bool isFavorite, int rating)
    {
        double weight = rating switch
        {
            1 => OneStarWeight,
            2 => TwoStarsWeight,
            4 => FourStarsWeight,
            >= 5 => FiveStarsWeight,
            _ => NeutralWeight,
        };
        return isFavorite ? weight * FavoriteFactor : weight;
    }

    /// <summary>
    /// The tracks without the thumbs down of the user, in a random order weighted by <see cref="WeightOf"/>: the first
    /// n of them are a weighted random sample without repetition (each track gets the key ln(u) / weight with a uniform
    /// u in (0, 1]; the largest keys come first).
    /// </summary>
    internal static IQueryable<Track> Weighted(IQueryable<Track> tracks, WaveMpDbContext dbContext, Guid userId)
    {
        return WithoutDislikes(tracks, dbContext, userId)
            .Select(track => new
            {
                Track = track,
                Rating = dbContext.TrackRatings
                    .Where(rating => rating.UserId == userId && rating.TrackId == track.Id)
                    .Select(rating => (int?)rating.Rating)
                    .FirstOrDefault() ?? 0,
                IsFavorite = dbContext.Favorites.Any(favorite =>
                    favorite.UserId == userId && favorite.TrackId == track.Id),
            })
            .OrderByDescending(row => Math.Log(1.0 - EF.Functions.Random())
                / ((row.Rating == 1 ? OneStarWeight
                    : row.Rating == 2 ? TwoStarsWeight
                    : row.Rating == 4 ? FourStarsWeight
                    : row.Rating >= 5 ? FiveStarsWeight
                    : NeutralWeight)
                    * (row.IsFavorite ? FavoriteFactor : 1.0)))
            .Select(row => row.Track);
    }

    /// <summary>
    /// The tracks without the thumbs down of the user.
    /// </summary>
    internal static IQueryable<Track> WithoutDislikes(
        IQueryable<Track> tracks,
        WaveMpDbContext dbContext,
        Guid userId)
    {
        return tracks.Where(track => !dbContext.TrackDislikes.Any(dislike =>
            dislike.UserId == userId && dislike.TrackId == track.Id));
    }
}
