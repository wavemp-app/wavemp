using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using WaveMP.Core.Users.Permissions;
using WaveMP.Core.Users.Sessions;

namespace WaveMP.Service.Tokens;

/// <summary>
/// Accepts a validly signed token only while its session is active and belongs to the profile of the token, and adds
/// the current role and permissions of the profile. Ending the session, deleting the profile or changing its role or
/// permissions applies at once.
/// </summary>
public sealed class SessionPrincipalValidator(ISessionService sessions)
{
    /// <summary>
    /// Handler of <see cref="JwtBearerEvents.OnTokenValidated"/>. A request that the client aborts while its session
    /// is looked up is not authenticated, without an exception: the handler of the tokens would log the exception as
    /// an error, although nothing went wrong on the side of the server.
    /// </summary>
    public async Task ValidateAsync(TokenValidatedContext context)
    {
        CancellationToken requestAborted = context.HttpContext.RequestAborted;
        bool valid;
        try
        {
            valid = context.Principal is not null
                && await ValidatePrincipalAsync(context.Principal, requestAborted);
        }
        catch (OperationCanceledException) when (requestAborted.IsCancellationRequested)
        {
            context.Fail("The request was aborted.");
            return;
        }

        if (!valid)
        {
            context.Fail("The session is not active.");
        }
    }

    /// <summary>
    /// Checks the session of the principal and adds the claims of the role and the permissions. Returns <c>false</c>
    /// if the principal must be rejected.
    /// </summary>
    public async Task<bool> ValidatePrincipalAsync(ClaimsPrincipal principal, CancellationToken cancellationToken)
    {
        if (principal.Identity is not ClaimsIdentity identity
            || !Guid.TryParse(principal.FindFirstValue(WaveMpClaimTypes.SessionId), out Guid sessionId)
            || !Guid.TryParse(principal.FindFirstValue(WaveMpClaimTypes.Subject), out Guid userId))
        {
            return false;
        }

        ActiveSession? session = await sessions.GetActiveAsync(sessionId, cancellationToken);
        if (session is null || session.User.Id != userId)
        {
            return false;
        }

        // The role and the permissions always come from the database, never from the token.
        foreach (Claim claim in identity.Claims
            .Where(claim => claim.Type is WaveMpClaimTypes.Role or WaveMpClaimTypes.Permission)
            .ToList())
        {
            identity.RemoveClaim(claim);
        }

        identity.AddClaim(new Claim(WaveMpClaimTypes.Role, session.User.Role.ToString()));
        foreach (ProfilePermission permission in ProfilePermissions.Of(session.User))
        {
            identity.AddClaim(new Claim(WaveMpClaimTypes.Permission, permission.ToString()));
        }

        return true;
    }
}
