using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// The state of the Spotify connection of the profile.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<SpotifyConnectionStatusDto>))]
public enum SpotifyConnectionStatusDto
{
    /// <summary>
    /// The profile has not entered its Spotify developer app (client ID and secret) in its settings of services.
    /// </summary>
    NotConfigured,

    /// <summary>
    /// The app is entered, but no account is connected.
    /// </summary>
    NotConnected,

    /// <summary>
    /// An account is connected.
    /// </summary>
    Connected,

    /// <summary>
    /// Spotify no longer accepts the connection (access removed, or the app of the profile changed); connect again.
    /// </summary>
    AuthorizationFailed,
}
