using WaveMP.Data.Entities;

namespace WaveMP.Core.Users.ApiKeys;

/// <summary>
/// A personal API key as the profile and the admin see it; never the key itself.
/// </summary>
/// <param name="Id">Id of the key.</param>
/// <param name="UserId">Id of the profile the key belongs to.</param>
/// <param name="UserName">Name of the profile.</param>
/// <param name="Name">Name of the key.</param>
/// <param name="Prefix">The first characters of the key, to recognize it.</param>
/// <param name="Permissions">What the key allows now (see <see cref="ApiKeyPermissions.Effective"/>).</param>
/// <param name="CreatedAt">When the key was created.</param>
/// <param name="LastUsedAt">When the key was used the last time; <c>null</c> if never.</param>
public sealed record ApiKeyView(
    Guid Id,
    Guid UserId,
    string UserName,
    string Name,
    string Prefix,
    IReadOnlyList<ApiKeyPermission> Permissions,
    DateTimeOffset CreatedAt,
    DateTimeOffset? LastUsedAt)
{
    /// <summary>
    /// The view of a key read with its user.
    /// </summary>
    public static ApiKeyView Of(ApiKey key)
    {
        User user = key.User ?? throw new InvalidOperationException("The key was read without its user.");
        return new ApiKeyView(
            key.Id,
            key.UserId,
            user.Name,
            key.Name,
            key.Prefix,
            ApiKeyPermissions.Effective(key.Permissions, user),
            key.CreatedAt,
            key.LastUsedAt);
    }
}
