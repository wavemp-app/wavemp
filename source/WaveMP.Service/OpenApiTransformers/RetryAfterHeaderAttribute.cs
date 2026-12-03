namespace WaveMP.Service.OpenApiTransformers;

/// <summary>
/// Marks an action that may answer <see cref="StatusCode"/> with a <c>Retry-After</c> header (whole seconds), so
/// <see cref="RetryAfterHeaderTransformer"/> describes the header in the OpenAPI document.
/// </summary>
/// <param name="statusCode">The status code of the answers that carry the header.</param>
/// <param name="description">When the header is sent and what it says.</param>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
public sealed class RetryAfterHeaderAttribute(int statusCode, string description) : Attribute
{
    public int StatusCode { get; } = statusCode;

    public string Description { get; } = description;
}
