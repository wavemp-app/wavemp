namespace WaveMP.Core.Caching.Covers;

/// <summary>
/// Delivers the covers of tracks and albums by the one fixed rule of the covers (see
/// <see cref="Library.Covers.CoverResolver"/>): scaled from the cache with a size, as stored without one. Covers whose
/// file is missing or unreadable are skipped; without a readable cover the clients show their placeholder.
/// </summary>
public interface ICoverCacheService
{
    /// <summary>
    /// The cover of a track: the picture of its album, otherwise its own cover (its picture file, otherwise its
    /// embedded picture); never the cover of another track or the picture of an artist.
    /// </summary>
    /// <param name="trackId">Id of the track.</param>
    /// <param name="size">Requested width and height in pixels, rounded up to a size of <see cref="CoverSizes"/>;
    /// <c>null</c> for the picture as stored.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    Task<CoverDeliveryResult> GetTrackCoverAsync(
        Guid trackId,
        int? size,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The own cover of a track (its picture file, otherwise its embedded picture), also when it shows the picture of
    /// its album instead, e.g. for the editor of the track.
    /// </summary>
    /// <param name="trackId">Id of the track.</param>
    /// <param name="size">Requested width and height in pixels, rounded up to a size of <see cref="CoverSizes"/>;
    /// <c>null</c> for the picture as stored.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    Task<CoverDeliveryResult> GetTrackOwnCoverAsync(
        Guid trackId,
        int? size,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The picture of an album: its picture file or its picture kept in the data folder; never a picture embedded in
    /// its tracks or the picture of an artist.
    /// </summary>
    /// <param name="albumId">Id of the album.</param>
    /// <param name="size">Requested width and height in pixels, rounded up to a size of <see cref="CoverSizes"/>;
    /// <c>null</c> for the picture as stored.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    Task<CoverDeliveryResult> GetAlbumCoverAsync(
        Guid albumId,
        int? size,
        CancellationToken cancellationToken = default);
}
