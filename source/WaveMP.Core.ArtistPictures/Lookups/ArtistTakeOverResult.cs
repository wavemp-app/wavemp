namespace WaveMP.Core.ArtistPictures.Lookups;

/// <summary>
/// The outcome of taking a candidate over as the online picture of an artist.
/// </summary>
/// <param name="Status">Outcome; <see cref="ArtistLookupStatus.Found"/> when the picture was taken over.</param>
public sealed record ArtistTakeOverResult(ArtistLookupStatus Status)
{
    /// <summary>
    /// How long the service still limits the requests; with <see cref="ArtistLookupStatus.RateLimited"/> only,
    /// <c>null</c> if unknown.
    /// </summary>
    public TimeSpan? RetryAfter { get; init; }

    public static ArtistTakeOverResult Failed(ArtistLookupStatus status, TimeSpan? retryAfter = null)
    {
        return new ArtistTakeOverResult(status) { RetryAfter = retryAfter };
    }
}
