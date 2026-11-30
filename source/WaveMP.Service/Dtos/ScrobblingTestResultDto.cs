using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// What the test of the connection with a scrobbling service found.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<ScrobblingTestResultDto>))]
public enum ScrobblingTestResultDto
{
    /// <summary>
    /// The service accepts the access of the profile; a connection marked as rejected before works again.
    /// </summary>
    Working,

    /// <summary>
    /// The service no longer accepts the access (e.g. revoked in the settings of the service); connect it again.
    /// </summary>
    Rejected,

    /// <summary>
    /// The service cannot be reached, or the server has no working API account for it; try again later.
    /// </summary>
    Unavailable,

    /// <summary>
    /// The stored access cannot be decrypted (e.g. the keys of the data folder were lost); connect it again.
    /// </summary>
    Unreadable,
}
