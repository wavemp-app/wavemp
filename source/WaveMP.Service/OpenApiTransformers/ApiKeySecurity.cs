using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.OpenApi;
using WaveMP.Data.Entities;
using WaveMP.Service.ApiKeys;

namespace WaveMP.Service.OpenApiTransformers;

/// <summary>
/// The security requirement of the personal API keys of an operation, with the permission the operation needs as its
/// role (OpenAPI 3.1 allows roles for every kind of security scheme), and the 403 of a key without the permission.
/// </summary>
internal static class ApiKeySecurity
{
    private const string ProblemSchemaId = "ProblemDetails";

    /// <summary>
    /// The requirement of the operation; <c>null</c> if it does not accept API keys.
    /// </summary>
    public static OpenApiSecurityRequirement? Requirement(ApiDescription description, OpenApiDocument? document)
    {
        ApiKeyPermission? permission = ApiKeyEndpoints.RequiredPermission(
            [.. description.ActionDescriptor.EndpointMetadata],
            description.HttpMethod ?? HttpMethods.Get);
        return permission is { } required
            ? new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference(ApiKeyDefaults.AuthenticationScheme, document)] =
                    [required.ToString()],
            }
            : null;
    }

    /// <summary>
    /// Adds the 403 of a key to an operation that does not describe a 403 yet: a key without the permission, or, if the
    /// operation does not accept keys (<paramref name="acceptsKeys"/> false), any key.
    /// </summary>
    public static void AddForbiddenResponse(OpenApiOperation operation, OpenApiDocument? document, bool acceptsKeys)
    {
        operation.Responses ??= [];
        if (operation.Responses.ContainsKey("403"))
        {
            return;
        }

        operation.Responses["403"] = new OpenApiResponse
        {
            Description = acceptsKeys
                ? "The API key of the request does not have the permission the operation needs (code auth.forbidden)."
                : "The operation does not accept API keys, and the request has one (code auth.forbidden).",
            Content = new Dictionary<string, OpenApiMediaType>
            {
                ["application/problem+json"] = new OpenApiMediaType
                {
                    Schema = new OpenApiSchemaReference(ProblemSchemaId, document),
                },
            },
        };
    }
}
