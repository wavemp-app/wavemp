using WaveMP.Core.Users.ApiKeys;
using WaveMP.Data.Entities;
using WaveMP.Service.Dtos;

namespace WaveMP.Service.Mappings;

public static class ApiKeyMappingExtensions
{
    public static ApiKeyDto ToDto(this ApiKeyView key)
    {
        return new ApiKeyDto
        {
            Id = key.Id,
            Profile = new ApiKeyOwnerDto { Id = key.UserId, Name = key.UserName },
            Name = key.Name,
            Prefix = key.Prefix,
            Permissions = [.. key.Permissions.Select(ToDto)],
            CreatedAt = key.CreatedAt,
            LastUsedAt = key.LastUsedAt,
        };
    }

    public static ApiKeyPermissionsDto ToDto(this IReadOnlyList<ApiKeyPermission> permissions)
    {
        return new ApiKeyPermissionsDto { Permissions = [.. permissions.Select(ToDto)] };
    }

    public static ApiKeyPermissionDto ToDto(this ApiKeyPermission permission)
    {
        return permission switch
        {
            ApiKeyPermission.ReadLibrary => ApiKeyPermissionDto.ReadLibrary,
            ApiKeyPermission.ControlPlayback => ApiKeyPermissionDto.ControlPlayback,
            ApiKeyPermission.ManageCollection => ApiKeyPermissionDto.ManageCollection,
            ApiKeyPermission.Upload => ApiKeyPermissionDto.Upload,
            ApiKeyPermission.Admin => ApiKeyPermissionDto.Admin,
            _ => throw new ArgumentOutOfRangeException(nameof(permission), permission, "Unknown permission."),
        };
    }

    public static ApiKeyPermission ToEntity(this ApiKeyPermissionDto permission)
    {
        return permission switch
        {
            ApiKeyPermissionDto.ReadLibrary => ApiKeyPermission.ReadLibrary,
            ApiKeyPermissionDto.ControlPlayback => ApiKeyPermission.ControlPlayback,
            ApiKeyPermissionDto.ManageCollection => ApiKeyPermission.ManageCollection,
            ApiKeyPermissionDto.Upload => ApiKeyPermission.Upload,
            ApiKeyPermissionDto.Admin => ApiKeyPermission.Admin,
            _ => throw new ArgumentOutOfRangeException(nameof(permission), permission, "Unknown permission."),
        };
    }

    public static ValidationErrorCodeDto ToDto(this ApiKeyValidationCode code)
    {
        return code switch
        {
            ApiKeyValidationCode.Required => ValidationErrorCodeDto.Required,
            ApiKeyValidationCode.MaxLength => ValidationErrorCodeDto.MaxLength,
            ApiKeyValidationCode.MinItems => ValidationErrorCodeDto.MinItems,
            ApiKeyValidationCode.Duplicate => ValidationErrorCodeDto.Duplicate,
            ApiKeyValidationCode.InvalidFormat => ValidationErrorCodeDto.InvalidFormat,
            ApiKeyValidationCode.InvalidValue => ValidationErrorCodeDto.InvalidValue,
            _ => throw new ArgumentOutOfRangeException(nameof(code), code, "Unknown validation code."),
        };
    }
}
