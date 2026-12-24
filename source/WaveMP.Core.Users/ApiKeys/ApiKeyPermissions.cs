using WaveMP.Core.Users.Permissions;
using WaveMP.Data.Entities;

namespace WaveMP.Core.Users.ApiKeys;

/// <summary>
/// Which permissions of API keys a profile may grant, and what a key allows. A profile grants only what it may do
/// itself: every profile reads, controls the playback and manages its collection; <see cref="ApiKeyPermission.Upload"/>
/// needs the permission to import files, <see cref="ApiKeyPermission.Admin"/> the admin role. A key never allows more
/// than its profile may do at the moment, so a permission the profile loses no longer applies to its keys.
/// </summary>
public static class ApiKeyPermissions
{
    private static readonly IReadOnlyList<ApiKeyPermission> _all = Enum.GetValues<ApiKeyPermission>();

    /// <summary>
    /// The permissions the profile may grant its keys, in the order of <see cref="ApiKeyPermission"/>.
    /// </summary>
    public static IReadOnlyList<ApiKeyPermission> GrantableBy(User user)
    {
        IReadOnlyList<ProfilePermission> profile = ProfilePermissions.Of(user);
        return [.. _all.Where(permission => permission switch
        {
            ApiKeyPermission.Upload => profile.Contains(ProfilePermission.ImportFiles),
            ApiKeyPermission.Admin => user.Role == UserRole.Admin,
            _ => true,
        })];
    }

    /// <summary>
    /// What a key with the <paramref name="granted"/> permissions allows the profile now: the granted permissions the
    /// profile still may grant, each once, in the order of <see cref="ApiKeyPermission"/>.
    /// </summary>
    public static IReadOnlyList<ApiKeyPermission> Effective(IEnumerable<ApiKeyPermission> granted, User user)
    {
        HashSet<ApiKeyPermission> keyPermissions = [.. granted];
        return [.. GrantableBy(user).Where(keyPermissions.Contains)];
    }
}
