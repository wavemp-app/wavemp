using WaveMP.Core.Users.Permissions;
using WaveMP.Data.Entities;

namespace WaveMP.Core.Users.ApiKeys;

/// <summary>
/// What a request may do: the role and the permissions of its profile, limited by the API key it uses. A key without
/// <see cref="ApiKeyPermission.Admin"/> acts as a profile with the role <see cref="UserRole.User"/>, and it may import
/// files only with <see cref="ApiKeyPermission.Upload"/>.
/// </summary>
/// <param name="Role">The role the request acts with.</param>
/// <param name="Permissions">The permissions of the profile the request has.</param>
/// <param name="KeyPermissions">What the API key of the request allows (see
/// <see cref="ApiKeyPermissions.Effective"/>); <c>null</c> for a request without a key.</param>
public sealed record ProfileAccess(
    UserRole Role,
    IReadOnlyList<ProfilePermission> Permissions,
    IReadOnlyList<ApiKeyPermission>? KeyPermissions)
{
    /// <summary>
    /// The access of a request of the user, with the API key it uses or without one.
    /// </summary>
    public static ProfileAccess Of(User user, ApiKey? key = null)
    {
        IReadOnlyList<ProfilePermission> profile = ProfilePermissions.Of(user);
        if (key is null)
        {
            return new ProfileAccess(user.Role, profile, null);
        }

        IReadOnlyList<ApiKeyPermission> granted = ApiKeyPermissions.Effective(key.Permissions, user);
        if (granted.Contains(ApiKeyPermission.Admin))
        {
            return new ProfileAccess(user.Role, profile, granted);
        }

        IReadOnlyList<ProfilePermission> permissions = granted.Contains(ApiKeyPermission.Upload)
            ? [.. profile.Where(permission => permission == ProfilePermission.ImportFiles)]
            : [];
        return new ProfileAccess(UserRole.User, permissions, granted);
    }
}
