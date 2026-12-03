namespace WaveMP.Core.ArtistPictures.Lookups;

/// <summary>
/// The preview of a candidate as WebP.
/// </summary>
/// <param name="Status">Outcome; the content is only set with <see cref="ArtistLookupStatus.Found"/>.</param>
/// <param name="Content">The picture; the receiver disposes it.</param>
public sealed record ArtistCandidatePreview(ArtistLookupStatus Status, Stream? Content)
{
    /// <summary>
    /// How long the service still limits the requests; with <see cref="ArtistLookupStatus.RateLimited"/> only,
    /// <c>null</c> if unknown.
    /// </summary>
    public TimeSpan? RetryAfter { get; init; }

    public static ArtistCandidatePreview Failed(ArtistLookupStatus status, TimeSpan? retryAfter = null)
    {
        return new ArtistCandidatePreview(status, null) { RetryAfter = retryAfter };
    }
}
