namespace WaveMP.Core.Settings.Groups;

/// <summary>
/// Settings of the trash of the media folder. Stored as the settings group <see cref="Key"/>; values missing in the
/// stored JSON keep the defaults below.
/// </summary>
public sealed class TrashSettings
{
    /// <summary>
    /// Key of the settings group.
    /// </summary>
    public const string Key = "trash";

    /// <summary>
    /// How many days a file stays in the trash before the clean-up of the trash deletes it for good.
    /// </summary>
    public int RetentionDays { get; init; } = 30;
}
