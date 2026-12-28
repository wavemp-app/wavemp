namespace WaveMP.Core.Settings.Validations;

/// <summary>
/// A rejected value of the settings of "Search on ...": the index of the entry (<c>null</c> for the list itself), its
/// field, the reason and the limit that applies (<see cref="SettingsErrorReason.TooLong"/> and
/// <see cref="SettingsErrorReason.TooMany"/>).
/// </summary>
public sealed record SearchServiceSettingsValidationError(
    int? Index,
    SearchServiceSettingsField Field,
    SettingsErrorReason Reason,
    int? Maximum = null);
