using WaveMP.Data.Projections;

namespace WaveMP.Data.Repositories;

/// <summary>
/// Reads title and artist of songs, albums and wanted songs, to search them on other services.
/// </summary>
public interface ISearchSubjectRepository
{
    /// <summary>
    /// Title and first artist of a track; <c>null</c> if it does not exist.
    /// </summary>
    Task<SearchSubjectRow?> FindTrackAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Title and album artist of an album, without the artist for a compilation; <c>null</c> if it does not exist.
    /// </summary>
    Task<SearchSubjectRow?> FindAlbumAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Title and artists of a wanted song as imported; <c>null</c> if it does not exist.
    /// </summary>
    Task<SearchSubjectRow?> FindWantedTrackAsync(Guid id, CancellationToken cancellationToken = default);
}
