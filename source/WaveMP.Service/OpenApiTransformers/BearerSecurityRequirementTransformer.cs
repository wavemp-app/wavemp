using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using WaveMP.Service.Tokens;

namespace WaveMP.Service.OpenApiTransformers;

/// <summary>
/// Marks every operation that needs a session with the bearer security requirement and, if it accepts personal API
/// keys, with the API key requirement as alternative (see <see cref="ApiKeySecurity"/>); operations that allow
/// anonymous access stay without one.
/// </summary>
internal sealed class BearerSecurityRequirementTransformer : IOpenApiOperationTransformer
{
    public Task TransformAsync(
        OpenApiOperation operation,
        OpenApiOperationTransformerContext context,
        CancellationToken cancellationToken)
    {
        IList<object> metadata = context.Description.ActionDescriptor.EndpointMetadata;
        if (!metadata.OfType<IAuthorizeData>().Any() || metadata.OfType<IAllowAnonymous>().Any())
        {
            return Task.CompletedTask;
        }

        operation.Security =
        [
            new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference(TokenDefaults.SecuritySchemeName, context.Document)] = [],
            },
        ];
        OpenApiSecurityRequirement? apiKey = ApiKeySecurity.Requirement(context.Description, context.Document);
        if (apiKey is not null)
        {
            operation.Security.Add(apiKey);
        }

        // A request with a key is refused with 403 also by the operations that do not accept keys.
        ApiKeySecurity.AddForbiddenResponse(operation, context.Document, acceptsKeys: apiKey is not null);

        return Task.CompletedTask;
    }
}
