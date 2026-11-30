using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// Where the keys of a service come from.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<ServiceKeySourceDto>))]
public enum ServiceKeySourceDto
{
    /// <summary>
    /// No keys are set.
    /// </summary>
    None,

    /// <summary>
    /// The keys were entered in the settings of services and are stored encrypted.
    /// </summary>
    Settings,

    /// <summary>
    /// The keys come from environment variables of the server; they replace the settings and cannot be changed in
    /// the app.
    /// </summary>
    Environment,
}
