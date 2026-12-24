using Microsoft.AspNetCore.Authorization;
using WaveMP.Data.Entities;
using WaveMP.Service.Tokens;

namespace WaveMP.Service.ApiKeys;

/// <summary>
/// A request with a personal API key (claim <see cref="WaveMpClaimTypes.ApiKey"/>) needs the permission of the key the
/// endpoint asks for (see <see cref="ApiKeyEndpoints.RequiredPermission"/>); requests without a key pass. Part of
/// every policy of the controllers.
/// </summary>
public sealed class ApiKeyPermissionRequirement
    : AuthorizationHandler<ApiKeyPermissionRequirement>, IAuthorizationRequirement
{
    public static readonly ApiKeyPermissionRequirement Instance = new();

    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        ApiKeyPermissionRequirement requirement)
    {
        if (!context.User.HasClaim(claim => claim.Type == WaveMpClaimTypes.ApiKey))
        {
            context.Succeed(requirement);
            return Task.CompletedTask;
        }

        if (context.Resource is not HttpContext httpContext || httpContext.GetEndpoint() is not { } endpoint)
        {
            // Only endpoints are checked here; anything else is not open to API keys.
            return Task.CompletedTask;
        }

        ApiKeyPermission? required = ApiKeyEndpoints.RequiredPermission(
            [.. endpoint.Metadata],
            httpContext.Request.Method);
        if (required is { } permission
            && context.User.HasClaim(WaveMpClaimTypes.ApiKeyPermission, permission.ToString()))
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
