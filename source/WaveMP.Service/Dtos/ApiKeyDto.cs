namespace WaveMP.Service.Dtos;

/// <summary>
/// A personal API key of a profile; never the key itself.
/// </summary>
public sealed class ApiKeyDto
{
    /// <summary>
    /// Id of the key.
    /// </summary>
    public required Guid Id { get; init; }

    /// <summary>
    /// The profile the key belongs to.
    /// </summary>
    public required ApiKeyOwnerDto Profile { get; init; }

    /// <summary>
    /// The name the profile gave the key.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// The first characters of the key, to recognize it, e.g. "wmp_AbCd1234".
    /// </summary>
    public required string Prefix { get; init; }

    /// <summary>
    /// What the key allows now, in a fixed order: the granted permissions the profile still may grant.
    /// </summary>
    public required IReadOnlyList<ApiKeyPermissionDto> Permissions { get; init; }

    /// <summary>
    /// When the key was created.
    /// </summary>
    public required DateTimeOffset CreatedAt { get; init; }

    /// <summary>
    /// When the key was used the last time, recorded at most once a minute; null if it was never used.
    /// </summary>
    public required DateTimeOffset? LastUsedAt { get; init; }
}
