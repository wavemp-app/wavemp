using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// The state of the connection of the profile to a kind of media server.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<MediaServerConnectionStatusDto>))]
public enum MediaServerConnectionStatusDto
{
    /// <summary>
    /// No server of this kind is connected.
    /// </summary>
    NotConnected,

    /// <summary>
    /// A server is connected.
    /// </summary>
    Connected,

    /// <summary>
    /// The server no longer accepts the stored token, key or password, or another server answers at its address;
    /// connect it again.
    /// </summary>
    AuthorizationFailed,
}
