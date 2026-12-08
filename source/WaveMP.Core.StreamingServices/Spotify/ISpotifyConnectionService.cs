using WaveMP.Core.StreamingServices.Results;

namespace WaveMP.Core.StreamingServices.Spotify;

/// <summary>
/// The Spotify account of a profile: connecting it with the authorization code flow of Spotify, testing and
/// disconnecting it. Every method only reads or changes the connection of the profile it names.
/// </summary>
public interface ISpotifyConnectionService
{
    Task<SpotifyConnectionState> GetStateAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// The address at Spotify on which the user allows WaveMP to act for the account. Spotify sends the browser back
    /// to <paramref name="redirectUri"/>, which must be registered in the developer app exactly like this.
    /// </summary>
    Task<StreamingResult<SpotifyAuthorization>> CreateAuthorizationAsync(
        Guid userId,
        string redirectUri,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Connects the account with the code and the state Spotify passed to the redirect address, and replaces an
    /// earlier connection of the profile.
    /// </summary>
    /// <exception cref="WaveMP.Data.Repositories.UserNotFoundException">The profile was deleted.</exception>
    Task<SpotifyConnectResult> ConnectAsync(
        Guid userId,
        string code,
        string state,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes the connection and its credentials. Returns <c>false</c> if there was none.
    /// </summary>
    Task<bool> DisconnectAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Asks Spotify for the account of the connection, records its name and subscription and returns the state
    /// afterwards; a connection Spotify refuses becomes <see cref="SpotifyConnectionStatus.AuthorizationFailed"/>.
    /// </summary>
    Task<StreamingResult<SpotifyConnectionState>> TestAsync(
        Guid userId,
        CancellationToken cancellationToken = default);
}
