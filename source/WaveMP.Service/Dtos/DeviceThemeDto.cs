namespace WaveMP.Service.Dtos;

/// <summary>
/// The theme a device of the current profile shows: its own theme, otherwise the theme of the profile.
/// </summary>
public sealed class DeviceThemeDto
{
    /// <summary>
    /// Whether the device shows the theme of the profile or a theme of its own.
    /// </summary>
    public required DeviceThemeScopeDto Scope { get; init; }

    /// <summary>
    /// The theme the device shows, with its appearance.
    /// </summary>
    public required ThemeSettingsDto Theme { get; init; }
}
