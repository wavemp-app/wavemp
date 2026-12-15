using System.ComponentModel.DataAnnotations;
using WaveMP.Core.Users.Settings;

namespace WaveMP.Service.Dtos;

/// <summary>
/// Chooses the theme of a device of the current profile: the theme of the profile, or a theme only this device shows.
/// </summary>
public sealed class SetDeviceThemeDto
{
    /// <summary>
    /// Whose theme the device shows. Profile lets the device show the theme of the profile again; id and appearance
    /// are then ignored.
    /// </summary>
    [Required]
    public required DeviceThemeScopeDto? Scope { get; init; }

    /// <summary>
    /// Id of the own theme of the device, up to 64 lower-case letters and digits in words separated by single
    /// hyphens, e.g. "petal"; required with the scope Device. The server keeps any valid id; the clients offer the
    /// themes they know.
    /// </summary>
    [MaxLength(ThemeIds.MaxLength)]
    [RegularExpression(ThemeIds.Pattern)]
    public string? Id { get; init; }

    /// <summary>
    /// Which variant of its own theme the device shows; required with the scope Device.
    /// </summary>
    public ThemeAppearanceDto? Appearance { get; init; }
}
