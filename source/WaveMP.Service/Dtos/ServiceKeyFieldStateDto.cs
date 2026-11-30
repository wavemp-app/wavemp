namespace WaveMP.Service.Dtos;

/// <summary>
/// A value of the keys of a service: whether it is set and its rules. The value itself is never returned.
/// </summary>
public sealed class ServiceKeyFieldStateDto
{
    public required ServiceKeyFieldDto Field { get; init; }

    /// <summary>
    /// Whether a value is set.
    /// </summary>
    public required bool IsSet { get; init; }

    /// <summary>
    /// Longest valid value. Valid values consist of letters (A to Z) and digits only.
    /// </summary>
    public required int MaxLength { get; init; }

    /// <summary>
    /// The environment variable that can set the value instead of the settings, or null.
    /// </summary>
    public string? EnvironmentVariable { get; init; }
}
