namespace WaveMP.Core.Settings.Validations;

/// <summary>
/// A rejected value of the settings of the import folder, with the limits that apply.
/// </summary>
public sealed record ImportFolderSettingsValidationError(
    ImportFolderSettingsField Field,
    SettingsErrorReason Reason,
    int? Minimum = null,
    int? Maximum = null);
