using System.ComponentModel.DataAnnotations;
using WaveMP.Core.Users.Settings;

namespace WaveMP.Service.Dtos;

/// <summary>
/// Changes the videos of the Now Playing view of the current profile. Missing or null values stay unchanged.
/// </summary>
public sealed class UpdateVideoSettingsDto
{
    /// <summary>
    /// Whether videos show the ambient light in the free area around their picture.
    /// </summary>
    public bool? AmbientMode { get; init; }

    /// <summary>
    /// Whether the cover and the visualization skip intro and outro of the sound of a music video.
    /// </summary>
    public bool? SkipIntroAndOutro { get; init; }

    /// <summary>
    /// Seconds a double click or double tap on the left or right half of the video jumps: 5, 10 or 15; other
    /// values are rejected with <c>invalid_value</c>.
    /// </summary>
    [AllowedValues(
        null,
        VideoSettingsLimits.SeekSecondsShort,
        VideoSettingsLimits.SeekSecondsDefault,
        VideoSettingsLimits.SeekSecondsLong)]
    public int? SeekSeconds { get; init; }
}
