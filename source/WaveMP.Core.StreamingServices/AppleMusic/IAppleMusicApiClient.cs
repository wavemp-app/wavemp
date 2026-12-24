namespace WaveMP.Core.StreamingServices.AppleMusic;

/// <summary>
/// Sends read requests to the Apple Music API for the library of a user: with the developer token of the server and
/// the Music User Token the user got by signing in through MusicKit. Never throws for network errors; the answer says
/// what happened.
/// </summary>
public interface IAppleMusicApiClient
{
    /// <summary>
    /// Sends a GET request.
    /// </summary>
    /// <param name="developerToken">The developer token of the server.</param>
    /// <param name="musicUserToken">The Music User Token of the user; never stored or logged.</param>
    /// <param name="pathAndQuery">The path relative to <see cref="AppleMusicEndpoints.Api"/>, with the query, its
    /// values escaped.</param>
    /// <param name="cancellationToken">Aborts the request.</param>
    Task<AppleMusicApiResponse> GetAsync(
        string developerToken,
        string musicUserToken,
        string pathAndQuery,
        CancellationToken cancellationToken = default);
}
