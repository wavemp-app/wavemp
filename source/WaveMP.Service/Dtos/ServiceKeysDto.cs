namespace WaveMP.Service.Dtos;

/// <summary>
/// The keys of the external services of the server. The list is short and fixed, so it is not paged.
/// </summary>
public sealed class ServiceKeysDto
{
    public required IReadOnlyList<ServiceKeyDto> Services { get; init; }
}
