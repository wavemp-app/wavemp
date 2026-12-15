using WaveMP.Data.Entities;

namespace WaveMP.Core.Devices.Themes;

/// <summary>
/// Chooses the theme of a device: the theme of the profile, or a theme of its own.
/// </summary>
/// <param name="Scope">Whose theme the device shows.</param>
/// <param name="ThemeId">Id of the own theme; required with <see cref="DeviceThemeScope.Device"/>, ignored with
/// <see cref="DeviceThemeScope.Profile"/>.</param>
/// <param name="Appearance">Variant of the own theme; required with <see cref="DeviceThemeScope.Device"/>, ignored
/// with <see cref="DeviceThemeScope.Profile"/>.</param>
public sealed record SetDeviceThemeCommand(DeviceThemeScope Scope, string? ThemeId, ThemeAppearance? Appearance);
