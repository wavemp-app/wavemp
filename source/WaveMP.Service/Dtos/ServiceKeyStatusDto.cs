using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// The state of the keys of a service.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<ServiceKeyStatusDto>))]
public enum ServiceKeyStatusDto
{
    /// <summary>
    /// No keys are set; the features that need them are off.
    /// </summary>
    NotSet,

    /// <summary>
    /// The keys are set but were not tested since they were saved (or since the start, for keys of the environment).
    /// </summary>
    NotTested,

    /// <summary>
    /// The last test was accepted by the service.
    /// </summary>
    Working,

    /// <summary>
    /// The last test failed, or the stored keys cannot be read; <c>failure</c> says why.
    /// </summary>
    Failed,
}
