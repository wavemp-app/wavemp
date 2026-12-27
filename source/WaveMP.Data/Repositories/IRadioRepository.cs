using WaveMP.Data.Projections;

namespace WaveMP.Data.Repositories;

/// <summary>
/// Reads what the radio chooses its songs from: the listening of the user and the tracks of the library. Nothing is
/// tracked.
/// </summary>
public interface IRadioRepository
{
    /// <summary>
    /// Whether the genre, mood, artist, album or track exists.
    /// </summary>
    Task<bool> ExistsAsync(RadioSeedType type, Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// The name of the genre, mood or artist, or the title of the album or track, as shown; <c>null</c> if it does not
    /// exist.
    /// </summary>
    Task<string?> FindNameAsync(RadioSeedType type, Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// The normalized names (see <see cref="Texts.NameKeys"/>) of all genres of the library by their id; the radio
    /// tells close and far genres apart by them.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, string>> ListGenreKeysAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// The newest plays of the user, at most <paramref name="limit"/>, the newest first.
    /// </summary>
    Task<IReadOnlyList<RadioPlayRow>> ListPlaysAsync(
        Guid userId,
        int limit,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The tracks with what the radio weighs for the user, in no particular order; ids of missing tracks are left out.
    /// </summary>
    Task<IReadOnlyList<RadioTrackRow>> ListTracksAsync(
        Guid userId,
        IReadOnlyCollection<Guid> trackIds,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The tracks of the album, of the artist (<see cref="RadioSeedType.Artist"/>) or the track itself, at most
    /// <paramref name="limit"/>; the radio of an album, an artist or a song starts from them.
    /// </summary>
    Task<IReadOnlyList<RadioTrackRow>> ListSeedTracksAsync(
        Guid userId,
        RadioSeedType type,
        Guid id,
        int limit,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The tracks the radio may choose, see <see cref="RadioCandidateQuery"/>.
    /// </summary>
    Task<IReadOnlyList<RadioTrackRow>> ListCandidatesAsync(
        RadioCandidateQuery query,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// How the user listened to the tracks; tracks the user never played nor skipped are missing.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, RadioTrackStats>> ListStatsAsync(
        Guid userId,
        IReadOnlyCollection<Guid> trackIds,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The tracks that share a playlist of the user with one of the seed tracks, each with the number of such
    /// playlists; the seed tracks themselves are missing. At most <paramref name="limit"/>, those in the most such
    /// playlists first.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, int>> ListPlaylistNeighborsAsync(
        Guid userId,
        IReadOnlyCollection<Guid> seedTrackIds,
        int limit,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The artists the user marked as favorite and the artists of the albums the user marked as favorite.
    /// </summary>
    Task<IReadOnlyList<Guid>> ListFavoriteArtistIdsAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// The genres, moods and artists offered as radios: those the user listened to most among the newest
    /// <paramref name="plays"/> plays, then those with the most songs of the library; at most <paramref name="limit"/>
    /// each, and only with songs the user may hear on the radio.
    /// </summary>
    Task<RadioStationsRow> ListStationsAsync(
        Guid userId,
        int plays,
        int limit,
        CancellationToken cancellationToken = default);
}
