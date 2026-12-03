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
    /// <see cref="HashOf"/> is reduced modulo this to a number in (-2^31, 2^31), which <see cref="Weighted"/> turns
    /// into a uniform number in (0, 1). It never reaches 0, whose logarithm PostgreSQL refuses.
    /// </summary>
    private const long UniformRange = 1L << 31;

    /// <summary>
    /// The 64-bit hash of a UUID with a seed (PostgreSQL <c>uuid_hash_extended</c>), only for queries: the random
    /// number of a track in <see cref="Weighted"/>. The same id and seed always give the same hash, another seed an
    /// unrelated one.
    /// </summary>
    public static long HashOf(Guid id, long seed)
    {
        throw new NotSupportedException("Only translated to SQL by the database.");
    }

    /// <summary>
    /// Maps <see cref="HashOf"/> to the built-in function of PostgreSQL.
    /// </summary>
    internal static void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDbFunction(typeof(RandomSelection).GetMethod(nameof(HashOf))!)
            .HasName("uuid_hash_extended")
            .IsBuiltIn();
    }

    /// <summary>
    /// The tracks without the thumbs down of the user, in a random order weighted by <see cref="WeightOf"/>: the first
    /// n of them are a weighted random sample without repetition (each track gets the key ln(u) / weight with a uniform
    /// u in (0, 1); the largest keys come first). u is the hash of the id of the track with the seed, so the order
    /// only depends on the seed and the tracks, not on the plan of the query or the order in which the database reads
    /// the rows; a new seed for every selection (<see cref="RandomSeeds"/>) makes every selection a new random one.
    /// </summary>
    internal static IQueryable<Track> Weighted(
        IQueryable<Track> tracks,
        WaveMpDbContext dbContext,
        Guid userId,
        long seed)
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
            .OrderByDescending(row => Math.Log(
                    ((double)(HashOf(row.Track.Id, seed) % UniformRange) + UniformRange) / (2.0 * UniformRange))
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
