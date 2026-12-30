using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using WaveMP.Service.ApiKeys;

namespace WaveMP.Service.OpenApiTransformers;

/// <summary>
/// Describes the personal API keys as API key security scheme in the header of the OpenAPI document.
/// </summary>
internal sealed class ApiKeySecuritySchemeTransformer : IOpenApiDocumentTransformer
{
    public Task TransformAsync(
        OpenApiDocument document,
        OpenApiDocumentTransformerContext context,
        CancellationToken cancellationToken)
    {
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes[ApiKeyDefaults.AuthenticationScheme] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.ApiKey,
            In = ParameterLocation.Header,
            Name = ApiKeyDefaults.HeaderName,
            Description = "Personal API key of a profile for external tools, created with POST /api/v1/me/api-keys "
                + "and shown once. The request acts as the profile, limited to the permissions of the key: each "
                + "operation names the permission it needs (ApiKeyPermission) in its security requirement, and "
                + "answers 403 (code auth.forbidden) without it. Media URLs and tickets of the real-time connection "
                + "issued to a key end when the key is revoked. A wrong or revoked key answers 401 (code "
                + "auth.unauthorized). After 20 wrong keys from one address (an IPv6 address: its /64 network) "
                + "within a minute, every request with the header from there answers 429 (code "
                + "apikey.too_many_failures) with the rest of the minute in Retry-After, also with a valid key, "
                + "unless that key was used successfully within the last day.",
        };

        return Task.CompletedTask;
    }
}
