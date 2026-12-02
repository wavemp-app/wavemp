namespace WaveMP.Core.ArtistPictures.Lookups;

/// <summary>
/// Outcome of a step of the online lookup of artist pictures.
/// </summary>
public enum ArtistLookupStatus
{
    /// <summary>
    /// The step succeeded.
    /// </summary>
    Found,

    /// <summary>
    /// The artist does not exist.
    /// </summary>
    ArtistNotFound,

    /// <summary>
    /// The online lookup is switched off; no request was sent.
    /// </summary>
    Disabled,

    /// <summary>
    /// A service cannot be reached (no connection, timeout), failed or refused the request (e.g. HTTP 403), or
    /// answered something that cannot be read.
    /// </summary>
    Unavailable,

    /// <summary>
    /// A service limits the requests (HTTP 429, or 503 with which MusicBrainz limits them) for longer than WaveMP
    /// waits; no request goes to it until the wait it named has passed. Try again later.
    /// </summary>
    RateLimited,

    /// <summary>
    /// The service has no usable picture at the address of the candidate: it answered 404, or the content is no
    /// JPEG, PNG or WebP picture that can be decoded.
    /// </summary>
    NoPicture,

    /// <summary>
    /// No MusicBrainz artist was given and none is remembered for the artist.
    /// </summary>
    MusicBrainzArtistMissing,

    /// <summary>
    /// The candidate does not exist, expired or belongs to another artist.
    /// </summary>
    CandidateNotFound,

    /// <summary>
    /// Pictures cannot be processed: ffmpeg is missing or the data folder or the cache cannot be written.
    /// </summary>
    ProcessingUnavailable,
}
