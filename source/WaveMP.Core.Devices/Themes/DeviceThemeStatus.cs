namespace WaveMP.Core.Devices.Themes;

/// <summary>
/// Outcome of choosing the theme of a device.
/// </summary>
public enum DeviceThemeStatus
{
    /// <summary>
    /// The choice is saved.
    /// </summary>
    Saved,

    /// <summary>
    /// The profile has no device with this id.
    /// </summary>
    NotFound,

    /// <summary>
    /// The choice is invalid; see <see cref="DeviceThemeResult.Errors"/>.
    /// </summary>
    Invalid,
}
