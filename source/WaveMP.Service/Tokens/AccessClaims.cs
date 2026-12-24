using System.Globalization;
using System.Security.Claims;
using WaveMP.Core.Users.ApiKeys;
using WaveMP.Core.Users.Permissions;
using WaveMP.Data.Entities;

namespace WaveMP.Service.Tokens;

/// <summary>
/// The claims of what a request may do: the role and the permissions of its profile and, for a request with a
/// personal API key, the key and its permissions. They always come from the database, never from a token.
/// </summary>
public static class AccessClaims
{
    /// <summary>
    /// Replaces the claims of the role, the permissions and the API key of the identity with those of the access.
    /// </summary>
    /// <param name="identity">The identity of the request.</param>
    /// <param name="access">What the request may do (see <see cref="ProfileAccess.Of"/>).</param>
    /// <param name="apiKeyId">Id of the API key of the request; <c>null</c> without a key.</param>
    public static void Apply(ClaimsIdentity identity, ProfileAccess access, Guid? apiKeyId)
    {
        foreach (Claim claim in identity.Claims
            .Where(claim => claim.Type is WaveMpClaimTypes.Role
                or WaveMpClaimTypes.Permission
                or WaveMpClaimTypes.ApiKey
                or WaveMpClaimTypes.ApiKeyPermission)
            .ToList())
        {
            identity.RemoveClaim(claim);
        }

        identity.AddClaim(new Claim(WaveMpClaimTypes.Role, access.Role.ToString()));
        foreach (ProfilePermission permission in access.Permissions)
        {
            identity.AddClaim(new Claim(WaveMpClaimTypes.Permission, permission.ToString()));
        }

        if (apiKeyId is not { } keyId || access.KeyPermissions is not { } keyPermissions)
        {
            return;
        }

        identity.AddClaim(new Claim(WaveMpClaimTypes.ApiKey, keyId.ToString("D", CultureInfo.InvariantCulture)));
        foreach (ApiKeyPermission permission in keyPermissions)
        {
            identity.AddClaim(new Claim(WaveMpClaimTypes.ApiKeyPermission, permission.ToString()));
        }
    }
}
