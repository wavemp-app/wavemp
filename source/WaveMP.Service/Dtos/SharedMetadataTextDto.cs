namespace WaveMP.Service.Dtos;

/// <summary>
/// A text field of several tracks.
/// </summary>
public sealed class SharedMetadataTextDto
{
    /// <summary>
    /// Whether all tracks have the same value.
    /// </summary>
    public required MetadataValueStateDto State { get; init; }

    /// <summary>
    /// The value of all tracks; null if they differ or none has a value.
    /// </summary>
    public string? Value { get; init; }
}
