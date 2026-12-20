using WaveMP.Core.Images.Covers;
using WaveMP.Core.OnlineMetadata.Updates;

namespace WaveMP.Core.OnlineMetadata.Pictures;

/// <summary>
/// The online part of the picture search of songs and albums: the releases of MusicBrainz that may be the song or
/// album, each once, whose front covers from the Cover Art Archive the admin can preview and apply. Applying writes the
/// one picture of the song (<c>Song.jpg</c>) or album (<c>cover.jpg</c>); the picture it replaces goes to the trash.
/// While the online search is switched off, nothing is sent.
/// </summary>
public interface IPictureSearchService
{
    /// <summary>
    /// The releases the song may be on, the best first.
    /// </summary>
    Task<PictureSearchResult> SearchTrackAsync(Guid trackId, CancellationToken cancellationToken = default);

    /// <summary>
    /// The releases the album may be, the best first.
    /// </summary>
    Task<PictureSearchResult> SearchAlbumAsync(Guid albumId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Downloads the front cover of the release and sets it as the picture of the song or album. The cover is
    /// downloaded first, so a failing Cover Art Archive changes nothing.
    /// </summary>
    Task<PictureApplyResult> ApplyAsync(
        LibraryCoverOwner owner,
        Guid releaseId,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// The outcome of applying the cover of a release.
/// </summary>
/// <param name="Error">Why the cover was not downloaded (<see cref="OnlineApplyError.Disabled"/>,
/// <see cref="OnlineApplyError.CoverNotFound"/>, <see cref="OnlineApplyError.Unavailable"/> or
/// <see cref="OnlineApplyError.RateLimited"/>); <c>null</c> once downloaded.</param>
/// <param name="Saved">What happened to the downloaded picture; <c>null</c> with an error.</param>
/// <param name="RetryAfter">How long the Cover Art Archive still limits the requests, with a limit.</param>
public sealed record PictureApplyResult(
    OnlineApplyError? Error,
    LibraryCoverSaveResult? Saved,
    TimeSpan? RetryAfter = null);
