using WaveMP.Core.StreamingServices.Results;

namespace WaveMP.Core.StreamingServices.YouTube;

/// <summary>
/// The Google account of a profile for the import of its YouTube playlists: connecting it with the OAuth 2.0 flow of
/// Google for web server apps (read-only scope <see cref="YouTubeEndpoints.Scope"/>), with the OAuth client of the
/// server, testing and disconnecting it. Every method only reads or changes the connection of the profile it names.
/// </summary>
public interface IYouTubeConnectionService
{
    Task<YouTubeConnectionState> GetStateAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// The address at Google on which the user allows WaveMP to read the account. Google sends the browser back to
    /// <paramref name="redirectUri"/>, which must be an authorized redirect URI of the OAuth client exactly like this.
    /// </summary>
    Task<StreamingResult<YouTubeAuthorization>> CreateAuthorizationAsync(
        Guid userId,
        string redirectUri,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Connects the account with the code and the state Google passed to the redirect address, and replaces an
    /// earlier connection of the profile.
    /// </summary>
    /// <exception cref="WaveMP.Data.Repositories.UserNotFoundException">The profile was deleted.</exception>
    Task<YouTubeConnectResult> ConnectAsync(
        Guid userId,
        string code,
        string state,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes the connection and its credentials and revokes the access at Google. Returns <c>false</c> if there was
    /// none.
    /// </summary>
    Task<bool> DisconnectAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Asks YouTube for the channel of the account, records its name and returns the state afterwards; a connection
    /// Google refuses becomes <see cref="YouTubeConnectionStatus.AuthorizationFailed"/>.
    /// </summary>
    Task<StreamingResult<YouTubeConnectionState>> TestAsync(
        Guid userId,
        CancellationToken cancellationToken = default);
}
