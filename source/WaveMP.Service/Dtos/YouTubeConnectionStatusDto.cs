using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// The state of the YouTube connection of the profile.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<YouTubeConnectionStatusDto>))]
public enum YouTubeConnectionStatusDto
{
    /// <summary>
    /// The server has no OAuth client of Google; an admin enters it in the settings of services (service YouTube).
    /// </summary>
    NotConfigured,

    /// <summary>
    /// The client is entered, but the profile has not connected its Google account.
    /// </summary>
    NotConnected,

    /// <summary>
    /// An account is connected.
    /// </summary>
    Connected,

    /// <summary>
    /// Google no longer accepts the connection (access removed, refresh token expired, or the client of the server
    /// changed); connect again.
    /// </summary>
    AuthorizationFailed,
}
