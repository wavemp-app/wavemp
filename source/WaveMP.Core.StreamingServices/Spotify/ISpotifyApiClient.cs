namespace WaveMP.Core.StreamingServices.Spotify;

/// <summary>
/// Sends requests to the Web API of Spotify with the access token of an account. Never throws for network errors; the
/// answer says what happened.
/// </summary>
public interface ISpotifyApiClient
{
    /// <summary>
    /// Sends a request.
    /// </summary>
    /// <param name="accessToken">The access token of the account.</param>
    /// <param name="method">The HTTP method.</param>
    /// <param name="pathAndQuery">The path relative to <see cref="SpotifyEndpoints.Api"/>, with the query, its
    /// values escaped.</param>
    /// <param name="body">An object to send as JSON, or <c>null</c>.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    Task<SpotifyApiResponse> SendAsync(
        string accessToken,
        HttpMethod method,
        string pathAndQuery,
        object? body = null,
        CancellationToken cancellationToken = default);
}
