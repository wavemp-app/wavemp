namespace WaveMP.Service.Dtos;

/// <summary>
/// Changes the radios of the current profile. Missing or null values stay unchanged.
/// </summary>
public sealed class UpdateRadioSettingsDto
{
    /// <summary>
    /// Whether a thumbs down on the song a radio plays skips to the next song of the radio at once.
    /// </summary>
    public bool? SkipDisliked { get; init; }
}
