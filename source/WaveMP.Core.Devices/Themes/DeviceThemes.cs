using WaveMP.Core.Devices.Validations;
using WaveMP.Core.Users.Settings;
using WaveMP.Data.Entities;

namespace WaveMP.Core.Devices.Themes;

/// <summary>
/// The rules of the themes of devices: a device shows its own theme if it has one, otherwise the theme of its profile.
/// </summary>
public static class DeviceThemes
{
    /// <summary>
    /// The own theme of a device; <c>null</c> while it shows the theme of its profile.
    /// </summary>
    public static ThemeChoice? OwnThemeOf(Device device)
    {
        return device is { ThemeId: { } themeId, ThemeAppearance: { } appearance }
            ? new ThemeChoice(themeId, appearance)
            : null;
    }

    /// <summary>
    /// The theme a device shows: its own theme, otherwise the theme of the profile. A device the profile does not
    /// know yet (<paramref name="device"/> is <c>null</c>) shows the theme of the profile.
    /// </summary>
    public static DeviceThemeView Resolve(Device? device, UserSettings settings)
    {
        return device is not null && OwnThemeOf(device) is { } own
            ? new DeviceThemeView(DeviceThemeScope.Device, own)
            : new DeviceThemeView(
                DeviceThemeScope.Profile,
                new ThemeChoice(settings.ThemeId, settings.ThemeAppearance));
    }

    /// <summary>
    /// Checks a choice of the theme of a device; empty if it is valid. With the scope of the profile, id and
    /// appearance are not looked at.
    /// </summary>
    public static IReadOnlyList<DeviceValidationError> Validate(SetDeviceThemeCommand command)
    {
        List<DeviceValidationError> errors = [];
        if (!Enum.IsDefined(command.Scope))
        {
            errors.Add(new DeviceValidationError("scope", DeviceValidationCode.InvalidValue));
            return errors;
        }

        if (command.Scope == DeviceThemeScope.Profile)
        {
            return errors;
        }

        if (string.IsNullOrEmpty(command.ThemeId))
        {
            errors.Add(new DeviceValidationError("id", DeviceValidationCode.Required));
        }
        else if (command.ThemeId.Length > ThemeIds.MaxLength)
        {
            errors.Add(new DeviceValidationError("id", DeviceValidationCode.MaxLength, Max: ThemeIds.MaxLength));
        }
        else if (!ThemeIds.IsValid(command.ThemeId))
        {
            errors.Add(new DeviceValidationError("id", DeviceValidationCode.InvalidFormat));
        }

        if (command.Appearance is not { } appearance)
        {
            errors.Add(new DeviceValidationError("appearance", DeviceValidationCode.Required));
        }
        else if (!Enum.IsDefined(appearance))
        {
            errors.Add(new DeviceValidationError("appearance", DeviceValidationCode.InvalidValue));
        }

        return errors;
    }
}
