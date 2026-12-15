using WaveMP.Data.Entities;

namespace WaveMP.Core.Users.Permissions;

/// <summary>
/// The permissions of a role. Admins may do everything the administration offers, other profiles only listen and
/// keep their own collection. The endpoints behind the permissions need the admin role as well.
/// </summary>
public static class ProfilePermissions
{
    private static readonly IReadOnlyList<ProfilePermission> _adminPermissions = Enum.GetValues<ProfilePermission>();

    public static IReadOnlyList<ProfilePermission> Of(UserRole role)
    {
        return role == UserRole.Admin ? _adminPermissions : [];
    }
}
