namespace WaveMP.Core.OnlineMetadata.Clients;

/// <summary>
/// The answer of an online service to a request.
/// </summary>
public enum OnlineStatus
{
    /// <summary>
    /// The service answered with content.
    /// </summary>
    Found,

    /// <summary>
    /// The service knows nothing for the request (HTTP 404), e.g. a release without cover.
    /// </summary>
    NotFound,

    /// <summary>
    /// The service cannot be reached (no internet connection, timeout), failed, refused the request (e.g. HTTP 403)
    /// or answered something that cannot be read.
    /// </summary>
    Unavailable,

    /// <summary>
    /// The online search is switched off; no request was sent.
    /// </summary>
    Disabled,

    /// <summary>
    /// The service refused the API key of the request (HTTP 401 or 403). Only reported for tests of API keys
    /// (<see cref="OnlineGate.KeyTest"/>); other requests report it as <see cref="Unavailable"/>.
    /// </summary>
    Rejected,

    /// <summary>
    /// The service limits the requests (HTTP 429, or 503 with which MusicBrainz limits them) and asked for a longer
    /// wait than WaveMP waits, or kept refusing them. Until the wait it asked for has passed (see
    /// <see cref="OnlineRateLimits"/>), no further request is sent to its host; try again later.
    /// </summary>
    RateLimited,
}
