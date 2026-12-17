namespace WaveMP.Core.Settings.Groups;

/// <summary>
/// Changes the settings of the trash. Every <c>null</c> value keeps the current value.
/// </summary>
public sealed record UpdateTrashSettingsCommand(int? RetentionDays = null);
