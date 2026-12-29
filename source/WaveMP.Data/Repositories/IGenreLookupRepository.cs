using WaveMP.Data.Entities;
using WaveMP.Data.Projections;

namespace WaveMP.Data.Repositories;

/// <summary>
/// Data access of the lookup of missing genres: the tracks without genre, the proposals and the kept answers of the
/// services. A proposal counts only while its track has no genre in the library and an audio file.
/// </summary>
public interface IGenreLookupRepository
{
    /// <summary>
    /// Tracks without genre with a primary audio file to look up: first those that were never looked up, then those
    /// whose lookup found nothing (or whose applied proposal is gone again) before
    /// <paramref name="lookUpAgainBefore"/>, within both the ones found first first. Tracks with a proposal or a
    /// dismissed one are never listed.
    /// </summary>
    /// <param name="limit">Maximum number of tracks.</param>
    /// <param name="excluded">Tracks to leave out, e.g. those a running job already handled.</param>
    /// <param name="lookUpAgainBefore">Tracks looked up before this time without result are looked up again.</param>
    /// <param name="cancellationToken">Aborts the query.</param>
    Task<IReadOnlyList<GenreLookupTrackRow>> ListTracksToLookUpAsync(
        int limit,
        IReadOnlyCollection<Guid> excluded,
        DateTimeOffset lookUpAgainBefore,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Saves the result of a lookup, replacing the previous one. Returns <c>false</c> if the track is gone.
    /// </summary>
    Task<bool> SaveAsync(GenreLookup lookup, CancellationToken cancellationToken = default);

    /// <summary>
    /// The proposals of the tracks that have one and still no genre, by track.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, GenreProposalRow>> FindProposalsAsync(
        IReadOnlyCollection<Guid> trackIds,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Sets the status of the proposals of the tracks; only proposals that are still open change. Returns the number of
    /// changed proposals.
    /// </summary>
    Task<int> SetProposalStatusAsync(
        IReadOnlyCollection<Guid> trackIds,
        GenreLookupStatus status,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The name of the genre of the library with the normalized name, or <c>null</c> if the library has none.
    /// </summary>
    Task<string?> FindGenreNameAsync(string normalizedName, CancellationToken cancellationToken = default);

    /// <summary>
    /// The kept answer of a service, or <c>null</c> if there is none fetched at or after <paramref name="notBefore"/>.
    /// </summary>
    Task<IReadOnlyList<string>?> FindCachedAsync(
        string key,
        DateTimeOffset notBefore,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Keeps the answer of a service, replacing an older one.
    /// </summary>
    Task SaveCachedAsync(
        string key,
        IReadOnlyList<string> names,
        DateTimeOffset fetchedAt,
        CancellationToken cancellationToken = default);
}
