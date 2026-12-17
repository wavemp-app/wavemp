using System.ComponentModel.DataAnnotations;

namespace WaveMP.Service.Dtos;

/// <summary>
/// Changes the settings of the trash. Missing or null values stay unchanged.
/// </summary>
public sealed class UpdateTrashSettingsDto
{
    /// <summary>
    /// How many days a file stays in the trash; a shorter time applies with the next clean-up of the trash.
    /// </summary>
    [Range(1, 365)]
    public int? RetentionDays { get; init; }
}
