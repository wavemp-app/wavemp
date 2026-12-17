namespace WaveMP.Service.Dtos;

/// <summary>
/// Settings of the trash of the media folders.
/// </summary>
public sealed class TrashSettingsDto
{
    /// <summary>
    /// How many days a file stays in the trash (1 to 365) before the clean-up of the trash deletes it for good.
    /// </summary>
    public required int RetentionDays { get; init; }
}
