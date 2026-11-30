namespace WaveMP.Service.Dtos;

/// <summary>
/// Result of the test of the connection with a scrobbling service.
/// </summary>
public sealed class ScrobblingTestDto
{
    public required ScrobblingTestResultDto Result { get; init; }

    /// <summary>
    /// The state of the service after the test.
    /// </summary>
    public required ScrobblingServiceDto Service { get; init; }
}
