using WaveMP.Core.OnlineMetadata.Searches;

namespace WaveMP.Core.OnlineMetadata.Pictures;

/// <summary>
/// A release of MusicBrainz whose front cover (from the Cover Art Archive) may be the picture of a song or album.
/// </summary>
/// <param name="ReleaseId">The MusicBrainz id of the release; its cover is previewed and applied by it.</param>
/// <param name="Album">Title of the release.</param>
/// <param name="Artist">Artist of the release.</param>
/// <param name="Date">Date of the release: <c>YYYY</c>, <c>YYYY-MM</c> or <c>YYYY-MM-DD</c>.</param>
/// <param name="Country">Country of the release.</param>
/// <param name="Format">Format of its first medium, e.g. <c>CD</c>.</param>
/// <param name="Agreement">How well the release agrees with the song or album, 0 to 100.</param>
public sealed record PictureCandidate(
    Guid ReleaseId,
    string? Album,
    string? Artist,
    string? Date,
    string? Country,
    string? Format,
    int Agreement);

/// <summary>
/// The outcome of a picture search: the releases whose covers may be the picture, the best first.
/// </summary>
/// <param name="Status">The outcome of the online search.</param>
/// <param name="Candidates">The releases, the best first; empty unless searched.</param>
/// <param name="RetryAfter">How long MusicBrainz still limits the requests, with the status of a limit.</param>
public sealed record PictureSearchResult(
    OnlineSearchStatus Status,
    IReadOnlyList<PictureCandidate> Candidates,
    TimeSpan? RetryAfter = null);
