namespace WaveMP.Core.Settings.Validations;

/// <summary>
/// A rejected value of the settings of the trash, with the limits that apply.
/// </summary>
public sealed record TrashSettingsValidationError(
    TrashSettingsField Field,
    SettingsErrorReason Reason,
    int? Minimum = null,
    int? Maximum = null);
