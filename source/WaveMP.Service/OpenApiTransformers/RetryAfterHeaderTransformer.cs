using System.Globalization;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Net.Http.Headers;
using Microsoft.OpenApi;

namespace WaveMP.Service.OpenApiTransformers;

/// <summary>
/// Describes the <c>Retry-After</c> header (whole seconds) of the responses that actions name with
/// <see cref="RetryAfterHeaderAttribute"/>, e.g. the 503 of an online service that limits the requests. The header is
/// optional: it is only sent when the wait is known.
/// </summary>
internal sealed class RetryAfterHeaderTransformer : IOpenApiOperationTransformer
{
    public Task TransformAsync(
        OpenApiOperation operation,
        OpenApiOperationTransformerContext context,
        CancellationToken cancellationToken)
    {
        IEnumerable<RetryAfterHeaderAttribute> headers =
            context.Description.ActionDescriptor.EndpointMetadata.OfType<RetryAfterHeaderAttribute>();
        Describe(operation, headers);
        return Task.CompletedTask;
    }

    /// <summary>
    /// Adds the header to the responses of the operation that <paramref name="headers"/> name.
    /// </summary>
    internal static void Describe(OpenApiOperation operation, IEnumerable<RetryAfterHeaderAttribute> headers)
    {
        if (operation.Responses is null)
        {
            return;
        }

        foreach (RetryAfterHeaderAttribute header in headers)
        {
            string statusCode = header.StatusCode.ToString(CultureInfo.InvariantCulture);
            if (operation.Responses.TryGetValue(statusCode, out IOpenApiResponse? response)
                && response is OpenApiResponse concrete)
            {
                concrete.Headers ??= new Dictionary<string, IOpenApiHeader>(StringComparer.OrdinalIgnoreCase);
                concrete.Headers[HeaderNames.RetryAfter] = new OpenApiHeader
                {
                    Description = header.Description,
                    Required = false,
                    Schema = new OpenApiSchema { Type = JsonSchemaType.Integer, Format = "int64", Minimum = "1" },
                };
            }
        }
    }
}
