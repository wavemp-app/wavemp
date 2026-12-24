namespace WaveMP.Service.Dtos;

/// <summary>
/// The profile a personal API key belongs to.
/// </summary>
public sealed class ApiKeyOwnerDto
{
    /// <summary>
    /// Id of the profile.
    /// </summary>
    public required Guid Id { get; init; }

    /// <summary>
    /// Name of the profile.
    /// </summary>
    public required string Name { get; init; }
}
