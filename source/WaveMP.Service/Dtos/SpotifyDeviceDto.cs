namespace WaveMP.Service.Dtos;

/// <summary>
/// A device of the Spotify account (Spotify Connect).
/// </summary>
public sealed class SpotifyDeviceDto
{
    /// <summary>
    /// The ID of the device for SendSpotifyCommand; null for devices Spotify does not let others control.
    /// </summary>
    public string? Id { get; init; }

    public required string Name { get; init; }

    /// <summary>
    /// The kind of device as Spotify names it, e.g. <c>Computer</c>, <c>Smartphone</c>, <c>Speaker</c>.
    /// </summary>
    public required string Type { get; init; }

    /// <summary>
    /// Whether it is the device that plays or played last.
    /// </summary>
    public required bool IsActive { get; init; }

    /// <summary>
    /// Whether it does not accept commands.
    /// </summary>
    public required bool IsRestricted { get; init; }

    /// <summary>
    /// The volume from 0 to 100, if the device reports it.
    /// </summary>
    public int? VolumePercent { get; init; }

    public required bool SupportsVolume { get; init; }
}
