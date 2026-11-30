namespace WaveMP.Service.Dtos;

/// <summary>
/// The keys of an external service in the settings of services, without their values: stored secrets are never
/// returned.
/// </summary>
public sealed class ServiceKeyDto
{
    public required ExternalServiceDto Service { get; init; }

    public required ServiceKeyStatusDto Status { get; init; }

    /// <summary>
    /// Why the keys failed; only with status <c>Failed</c>, null otherwise.
    /// </summary>
    public ServiceKeyFailureDto? Failure { get; init; }

    public required ServiceKeySourceDto Source { get; init; }

    /// <summary>
    /// The values of the keys, in the order a client shows them.
    /// </summary>
    public required IReadOnlyList<ServiceKeyFieldStateDto> Fields { get; init; }

    /// <summary>
    /// When the keys were tested the last time; null while they were not tested.
    /// </summary>
    public DateTimeOffset? TestedAt { get; init; }

    /// <summary>
    /// When the keys were saved; null without stored keys and for keys of the environment.
    /// </summary>
    public DateTimeOffset? UpdatedAt { get; init; }
}
