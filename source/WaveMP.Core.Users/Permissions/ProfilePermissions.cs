using WaveMP.Data.Entities;

namespace WaveMP.Core.Users.Permissions;

/// <summary>
/// The permissions of a profile. Admins may do everything the administration offers, other profiles only listen and
/// keep their own collection, unless the admin allowed them to import files. The endpoints behind the other
/// permissions need the admin role as well.
/// </summary>
public static class ProfilePermissions
{
    private static readonly IReadOnlyList<ProfilePermission> _adminPermissions = Enum.GetValues<ProfilePermission>();

    private static readonly IReadOnlyList<ProfilePermission> _importPermissions = [ProfilePermission.ImportFiles];

    public static IReadOnlyList<ProfilePermission> Of(User user)
    {
        return Of(user.Role, user.CanImportFiles);
    }

    public static IReadOnlyList<ProfilePermission> Of(UserRole role, bool canImportFiles = false)
    {
        if (role == UserRole.Admin)
        {
            return _adminPermissions;
        }

        return canImportFiles ? _importPermissions : [];
    }
}
