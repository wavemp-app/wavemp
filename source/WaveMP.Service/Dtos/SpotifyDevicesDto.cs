namespace WaveMP.Service.Dtos;

/// <summary>
/// The devices of the Spotify account that are open now.
/// </summary>
public sealed class SpotifyDevicesDto
{
    public required IReadOnlyList<SpotifyDeviceDto> Devices { get; init; }
}
