using WaveMP.Core.Devices.Validations;

namespace WaveMP.Core.Devices.Themes;

/// <summary>
/// Outcome of choosing the theme of a device.
/// </summary>
/// <param name="Status">What happened.</param>
/// <param name="Theme">The theme the device shows now; <c>null</c> unless saved.</param>
/// <param name="Errors">Why the choice is invalid; empty otherwise.</param>
public sealed record DeviceThemeResult(
    DeviceThemeStatus Status,
    DeviceThemeView? Theme,
    IReadOnlyList<DeviceValidationError> Errors);
