using WaveMP.Data.Entities;

namespace WaveMP.Core.Users.ApiKeys;

/// <summary>
/// The rules of the names and permissions of new API keys.
/// </summary>
public static class ApiKeyRules
{
    public const string NameField = "name";

    public const string PermissionsField = "permissions";

    /// <summary>
    /// Checks the name of a key after removing the spaces at its ends: 1 to 100 characters without control
    /// characters. Returns <c>null</c> and the normalized name if it is valid.
    /// </summary>
    public static ApiKeyValidationError? ValidateName(string? name, out string normalized)
    {
        normalized = name?.Trim() ?? string.Empty;
        if (normalized.Length == 0)
        {
            return new ApiKeyValidationError(NameField, ApiKeyValidationCode.Required);
        }

        if (normalized.Length > ApiKeyLimits.NameMaxLength)
        {
            return new ApiKeyValidationError(
                NameField,
                ApiKeyValidationCode.MaxLength,
                Max: ApiKeyLimits.NameMaxLength);
        }

        return normalized.Any(char.IsControl)
            ? new ApiKeyValidationError(NameField, ApiKeyValidationCode.InvalidFormat)
            : null;
    }

    /// <summary>
    /// Checks the permissions of a key for the profile: at least one, each once, and only ones the profile may grant
    /// (see <see cref="ApiKeyPermissions.GrantableBy"/>). Returns <c>null</c> and the permissions in the order of
    /// <see cref="ApiKeyPermission"/> if they are valid.
    /// </summary>
    public static ApiKeyValidationError? ValidatePermissions(
        IReadOnlyCollection<ApiKeyPermission>? permissions,
        User user,
        out IReadOnlyList<ApiKeyPermission> normalized)
    {
        normalized = [];
        if (permissions is null)
        {
            return new ApiKeyValidationError(PermissionsField, ApiKeyValidationCode.Required);
        }

        if (permissions.Count == 0)
        {
            return new ApiKeyValidationError(PermissionsField, ApiKeyValidationCode.MinItems, Min: 1);
        }

        if (permissions.Distinct().Count() != permissions.Count)
        {
            return new ApiKeyValidationError(PermissionsField, ApiKeyValidationCode.Duplicate);
        }

        IReadOnlyList<ApiKeyPermission> grantable = ApiKeyPermissions.GrantableBy(user);
        if (permissions.Any(permission => !grantable.Contains(permission)))
        {
            return new ApiKeyValidationError(PermissionsField, ApiKeyValidationCode.InvalidValue);
        }

        normalized = ApiKeyPermissions.Effective(permissions, user);
        return null;
    }
}
