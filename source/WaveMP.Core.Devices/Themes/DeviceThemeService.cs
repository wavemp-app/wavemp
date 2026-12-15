using WaveMP.Core.Devices.Coordination;
using WaveMP.Core.Devices.Validations;
using WaveMP.Data.Entities;
using WaveMP.Data.Repositories;

namespace WaveMP.Core.Devices.Themes;

internal sealed class DeviceThemeService(
    IDeviceRepository devices,
    IUserRepository users,
    DeviceCoordinator coordinator) : IDeviceThemeService
{
    public async Task<DeviceThemeView?> GetAsync(
        Guid userId,
        string deviceId,
        CancellationToken cancellationToken = default)
    {
        UserSettings? settings = await FindSettingsAsync(userId, cancellationToken);
        if (settings is null)
        {
            return null;
        }

        Device? device = await devices.FindAsync(userId, deviceId, cancellationToken);
        return DeviceThemes.Resolve(device, settings);
    }

    public async Task<DeviceThemeResult> SetAsync(
        Guid userId,
        string deviceId,
        SetDeviceThemeCommand command,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<DeviceValidationError> errors = DeviceThemes.Validate(command);
        if (errors.Count > 0)
        {
            return new DeviceThemeResult(DeviceThemeStatus.Invalid, null, errors);
        }

        ThemeChoice? own = command.Scope == DeviceThemeScope.Device
            ? new ThemeChoice(command.ThemeId!, command.Appearance!.Value)
            : null;
        Device? device = await coordinator.SetThemeAsync(userId, deviceId, own, cancellationToken);
        UserSettings? settings = device is null ? null : await FindSettingsAsync(userId, cancellationToken);
        return settings is null
            ? new DeviceThemeResult(DeviceThemeStatus.NotFound, null, [])
            : new DeviceThemeResult(DeviceThemeStatus.Saved, DeviceThemes.Resolve(device, settings), []);
    }

    private async Task<UserSettings?> FindSettingsAsync(Guid userId, CancellationToken cancellationToken)
    {
        User? user = await users.FindAsync(userId, cancellationToken);
        return user is null ? null : user.Settings ?? new UserSettings { UserId = user.Id };
    }
}
