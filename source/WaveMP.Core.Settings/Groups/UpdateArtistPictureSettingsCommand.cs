namespace WaveMP.Core.Settings.Groups;

/// <summary>
/// Changes the settings of the artist pictures. Every <c>null</c> value keeps the current value.
/// </summary>
public sealed record UpdateArtistPictureSettingsCommand(bool? OnlineLookupEnabled = null);
