namespace WaveMP.Core.StreamingServices.YouTube;

/// <summary>
/// Sends read requests to the YouTube Data API v3 with the access token of an account. Never throws for network
/// errors; the answer says what happened.
/// </summary>
public interface IYouTubeApiClient
{
    /// <summary>
    /// Sends a GET request.
    /// </summary>
    /// <param name="accessToken">The access token of the account.</param>
    /// <param name="pathAndQuery">The path relative to <see cref="YouTubeEndpoints.Api"/>, with the query, its values
    /// escaped.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    Task<YouTubeApiResponse> GetAsync(
        string accessToken,
        string pathAndQuery,
        CancellationToken cancellationToken = default);
}
