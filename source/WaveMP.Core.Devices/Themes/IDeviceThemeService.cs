namespace WaveMP.Core.Devices.Themes;

/// <summary>
/// The theme of each device of a profile: the theme of the profile (the same on every device), or a theme only this
/// device shows. Clients ask for the theme of the device they run on and show it.
/// </summary>
public interface IDeviceThemeService
{
    /// <summary>
    /// The theme the device shows; a device the profile does not know yet shows the theme of the profile. Returns
    /// <c>null</c> if the profile does not exist.
    /// </summary>
    Task<DeviceThemeView?> GetAsync(Guid userId, string deviceId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gives a device of the profile a theme of its own, or lets it show the theme of the profile again. The open
    /// devices of the profile learn it at once.
    /// </summary>
    Task<DeviceThemeResult> SetAsync(
        Guid userId,
        string deviceId,
        SetDeviceThemeCommand command,
        CancellationToken cancellationToken = default);
}
