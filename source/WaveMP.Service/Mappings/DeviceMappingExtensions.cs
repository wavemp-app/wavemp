using WaveMP.Core.Devices.Devices;
using WaveMP.Core.Devices.Themes;
using WaveMP.Core.Devices.Validations;
using WaveMP.Data.Entities;
using WaveMP.Service.Dtos;

namespace WaveMP.Service.Mappings;

public static class DeviceMappingExtensions
{
    public static DeviceDto ToDto(this DeviceView device)
    {
        return new DeviceDto
        {
            Id = device.Id,
            Name = device.Name,
            ReportedName = device.ReportedName,
            CustomName = device.CustomName,
            Type = device.Type.ToDto(),
            Online = device.Online,
            RemoteControl = device.RemoteControl,
            Active = device.Active,
            LastActiveAt = device.LastActiveAt,
            OwnTheme = device.OwnTheme?.ToDto(),
        };
    }

    public static ThemeSettingsDto ToDto(this ThemeChoice theme)
    {
        return new ThemeSettingsDto { Id = theme.ThemeId, Appearance = theme.Appearance.ToDto() };
    }

    public static DeviceThemeDto ToDto(this DeviceThemeView theme)
    {
        return new DeviceThemeDto { Scope = theme.Scope.ToDto(), Theme = theme.Theme.ToDto() };
    }

    public static DeviceThemeScopeDto ToDto(this DeviceThemeScope scope)
    {
        return scope switch
        {
            DeviceThemeScope.Profile => DeviceThemeScopeDto.Profile,
            DeviceThemeScope.Device => DeviceThemeScopeDto.Device,
            _ => throw new ArgumentOutOfRangeException(nameof(scope), scope, "Unknown scope of a device theme."),
        };
    }

    public static DeviceThemeScope ToEntity(this DeviceThemeScopeDto scope)
    {
        return scope switch
        {
            DeviceThemeScopeDto.Profile => DeviceThemeScope.Profile,
            DeviceThemeScopeDto.Device => DeviceThemeScope.Device,
            _ => throw new ArgumentOutOfRangeException(nameof(scope), scope, "Unknown scope of a device theme."),
        };
    }

    public static SetDeviceThemeCommand ToCommand(this SetDeviceThemeDto request)
    {
        return new SetDeviceThemeCommand(
            request.Scope!.Value.ToEntity(),
            request.Id,
            request.Appearance?.ToEntity());
    }

    public static ValidationErrorCodeDto ToDto(this DeviceValidationCode code)
    {
        return code switch
        {
            DeviceValidationCode.Required => ValidationErrorCodeDto.Required,
            DeviceValidationCode.MaxLength => ValidationErrorCodeDto.MaxLength,
            DeviceValidationCode.MinItems => ValidationErrorCodeDto.MinItems,
            DeviceValidationCode.MaxItems => ValidationErrorCodeDto.MaxItems,
            DeviceValidationCode.OutOfRange => ValidationErrorCodeDto.OutOfRange,
            DeviceValidationCode.InvalidFormat => ValidationErrorCodeDto.InvalidFormat,
            DeviceValidationCode.InvalidValue => ValidationErrorCodeDto.InvalidValue,
            _ => throw new ArgumentOutOfRangeException(nameof(code), code, "Unknown validation code."),
        };
    }

    public static DeviceTypeDto ToDto(this DeviceType type)
    {
        return type switch
        {
            DeviceType.Desktop => DeviceTypeDto.Desktop,
            DeviceType.Phone => DeviceTypeDto.Phone,
            DeviceType.Tablet => DeviceTypeDto.Tablet,
            DeviceType.Tv => DeviceTypeDto.Tv,
            DeviceType.Watch => DeviceTypeDto.Watch,
            DeviceType.Other => DeviceTypeDto.Other,
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown device type."),
        };
    }

    public static DeviceType ToEntity(this DeviceTypeDto type)
    {
        return type switch
        {
            DeviceTypeDto.Desktop => DeviceType.Desktop,
            DeviceTypeDto.Phone => DeviceType.Phone,
            DeviceTypeDto.Tablet => DeviceType.Tablet,
            DeviceTypeDto.Tv => DeviceType.Tv,
            DeviceTypeDto.Watch => DeviceType.Watch,
            DeviceTypeDto.Other => DeviceType.Other,
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown device type."),
        };
    }
}
