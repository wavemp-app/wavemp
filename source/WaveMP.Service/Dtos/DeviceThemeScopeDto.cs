using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// Whose theme a device shows.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<DeviceThemeScopeDto>))]
public enum DeviceThemeScopeDto
{
    /// <summary>
    /// The theme of the profile (settings, group "theme"), the same on all devices without a theme of their own; the
    /// default.
    /// </summary>
    Profile,

    /// <summary>
    /// A theme of its own that only this device shows.
    /// </summary>
    Device,
}
