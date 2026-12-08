namespace WaveMP.Service.Dtos;

/// <summary>
/// The streaming services the profile can control from WaveMP, with their state.
/// </summary>
public sealed class StreamingServicesDto
{
    public required SpotifyConnectionDto Spotify { get; init; }

    public required AppleMusicStateDto AppleMusic { get; init; }
}
