namespace WaveMP.Core.Devices.Themes;

/// <summary>
/// Whose theme a device shows.
/// </summary>
public enum DeviceThemeScope
{
    /// <summary>
    /// The theme of the profile, the same on all devices that have no theme of their own; the default.
    /// </summary>
    Profile,

    /// <summary>
    /// A theme of its own that only this device shows.
    /// </summary>
    Device,
}
