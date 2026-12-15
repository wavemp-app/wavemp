namespace WaveMP.Core.Devices.Themes;

/// <summary>
/// The theme a device of a profile shows.
/// </summary>
/// <param name="Scope">Whether it is the theme of the profile or a theme of the device's own.</param>
/// <param name="Theme">The theme the device shows.</param>
public sealed record DeviceThemeView(DeviceThemeScope Scope, ThemeChoice Theme);
