using Microsoft.AspNetCore.Authorization;
using WaveMP.Data.Entities;
using WaveMP.Service.Tokens;

namespace WaveMP.Service.ApiKeys;

/// <summary>
/// Which permission of a personal API key an endpoint needs.
/// </summary>
public static class ApiKeyEndpoints
{
    /// <summary>
    /// The permission of an API key the endpoint needs for the HTTP method; <c>null</c> if the endpoint does not accept
    /// API keys. In this order:
    /// <list type="number">
    /// <item>The permission an <see cref="ApiKeyAccessAttribute"/> sets.</item>
    /// <item><see cref="ApiKeyPermission.Admin"/> for the endpoints of the administration (policy
    /// <see cref="AuthorizationPolicies.Admin"/>).</item>
    /// <item><see cref="ApiKeyPermission.Upload"/> for the imports (policy
    /// <see cref="AuthorizationPolicies.ImportFiles"/>).</item>
    /// <item>On an endpoint with <see cref="ApiKeyByMethodAttribute"/>: <see cref="ApiKeyPermission.ReadLibrary"/>
    /// for GET and HEAD, otherwise <see cref="ApiKeyPermission.ManageCollection"/>.</item>
    /// <item>Otherwise <c>null</c>: an endpoint nobody classified is closed to API keys, so a new endpoint never
    /// opens to keys by accident.</item>
    /// </list>
    /// </summary>
    public static ApiKeyPermission? RequiredPermission(IReadOnlyList<object> metadata, string httpMethod)
    {
        // The metadata of the action comes after the metadata of its controller.
        if (metadata.OfType<ApiKeyAccessAttribute>().LastOrDefault() is { } access)
        {
            return access.Permission;
        }

        List<string?> policies = [.. metadata.OfType<IAuthorizeData>().Select(data => data.Policy)];
        if (policies.Contains(AuthorizationPolicies.Admin))
        {
            return ApiKeyPermission.Admin;
        }

        if (policies.Contains(AuthorizationPolicies.ImportFiles))
        {
            return ApiKeyPermission.Upload;
        }

        if (!metadata.OfType<ApiKeyByMethodAttribute>().Any())
        {
            return null;
        }

        return HttpMethods.IsGet(httpMethod) || HttpMethods.IsHead(httpMethod)
            ? ApiKeyPermission.ReadLibrary
            : ApiKeyPermission.ManageCollection;
    }
}
