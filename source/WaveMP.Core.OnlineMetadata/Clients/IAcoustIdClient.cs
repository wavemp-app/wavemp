using WaveMP.Data.Entities;

namespace WaveMP.Core.OnlineMetadata.Clients;

/// <summary>
/// The web service of AcoustID, which identifies a recording by a fingerprint of its sound, with the API key of the
/// application of the admin. Fingerprint and key travel in the form of a POST, never in an address or a log. Requests
/// are sent one after the other, at most about 3 per second, and only while the lookup of genres is switched on
/// (<see cref="OnlineGate.GenreLookup"/>).
/// </summary>
public interface IAcoustIdClient
{
    /// <summary>
    /// The recordings of MusicBrainz whose sound matches the fingerprint (<c>POST v2/lookup</c> with
    /// <c>meta=recordingids</c>), the best match first; an empty list if AcoustID knows none.
    /// </summary>
    /// <param name="fingerprint">The compressed fingerprint of Chromaprint as base64 text.</param>
    /// <param name="duration">The duration of the whole audio file.</param>
    /// <param name="apiKey">The API key of the application.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    Task<OnlineResponse<IReadOnlyList<AcoustIdMatch>>> LookUpAsync(
        string fingerprint,
        TimeSpan duration,
        string apiKey,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Tests an API key for the settings of services: looks up a fixed AcoustID that belongs to no library, so nothing
    /// about the library is sent. An answer with the status <c>ok</c> means the key works, the error "invalid API key"
    /// (code 4) or 401/403 that AcoustID refuses it. Sent whether the lookup is switched on or not
    /// (<see cref="OnlineGate.KeyTest"/>).
    /// </summary>
    Task<ServiceKeyTestResult> CheckApiKeyAsync(string apiKey, CancellationToken cancellationToken = default);
}

/// <summary>
/// A match of AcoustID.
/// </summary>
/// <param name="Score">How well the sound matches, 0 to 1.</param>
/// <param name="RecordingIds">The recordings of MusicBrainz of the match.</param>
public sealed record AcoustIdMatch(double Score, IReadOnlyList<Guid> RecordingIds);
