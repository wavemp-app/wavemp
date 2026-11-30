using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// Why the keys of a service failed.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<ServiceKeyFailureDto>))]
public enum ServiceKeyFailureDto
{
    /// <summary>
    /// The service refused the keys: wrong, revoked or suspended.
    /// </summary>
    Rejected,

    /// <summary>
    /// The service could not be reached or did not answer as expected; the keys may still be right. Try again later.
    /// </summary>
    Unavailable,

    /// <summary>
    /// The stored keys cannot be decrypted, e.g. because the keys of the data folder (<c>/data/keys</c>) were lost;
    /// enter them again.
    /// </summary>
    Unreadable,
}
