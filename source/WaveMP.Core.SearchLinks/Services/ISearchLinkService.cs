using WaveMP.Core.SearchLinks.Links;

namespace WaveMP.Core.SearchLinks.Services;

/// <summary>
/// The search pages of songs, albums and wanted songs on the services of "Search on ...".
/// </summary>
public interface ISearchLinkService
{
    /// <summary>
    /// The search pages of a track by its first artist and title; <c>null</c> if the track does not exist.
    /// </summary>
    Task<SearchLinkSet?> ForTrackAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// The search pages of an album by its album artist (not for a compilation) and title; <c>null</c> if the album
    /// does not exist.
    /// </summary>
    Task<SearchLinkSet?> ForAlbumAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// The search pages of a wanted song by its artists and title as imported; <c>null</c> if it does not exist.
    /// </summary>
    Task<SearchLinkSet?> ForWantedTrackAsync(Guid id, CancellationToken cancellationToken = default);
}
