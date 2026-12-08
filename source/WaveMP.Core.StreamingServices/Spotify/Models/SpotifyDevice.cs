namespace WaveMP.Core.StreamingServices.Spotify.Models;

/// <summary>
/// A device of the account that Spotify can play on (Spotify Connect).
/// </summary>
/// <param name="Id">The ID of the device; <c>null</c> for devices Spotify does not let others control.</param>
/// <param name="Name">The name of the device.</param>
/// <param name="Type">The kind of device as Spotify names it, e.g. <c>Computer</c>, <c>Smartphone</c>,
/// <c>Speaker</c>.</param>
/// <param name="IsActive">Whether it is the device that plays or played last.</param>
/// <param name="IsRestricted">Whether it does not accept commands.</param>
/// <param name="VolumePercent">The volume from 0 to 100, if the device reports it.</param>
/// <param name="SupportsVolume">Whether its volume can be changed.</param>
public sealed record SpotifyDevice(
    string? Id,
    string Name,
    string Type,
    bool IsActive,
    bool IsRestricted,
    int? VolumePercent,
    bool SupportsVolume);
