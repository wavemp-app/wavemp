using WaveMP.Core.Settings.Groups;

namespace WaveMP.Core.Settings.Validations;

/// <summary>
/// Checks the settings of the trash before they are saved.
/// </summary>
public static class TrashSettingsValidator
{
    public const int MinRetentionDays = 1;
    public const int MaxRetentionDays = 365;

    /// <summary>
    /// All errors of the settings; an empty list means they are valid.
    /// </summary>
    public static IReadOnlyList<TrashSettingsValidationError> Validate(TrashSettings settings)
    {
        List<TrashSettingsValidationError> errors = [];
        if (settings.RetentionDays is < MinRetentionDays or > MaxRetentionDays)
        {
            errors.Add(new(
                TrashSettingsField.RetentionDays,
                SettingsErrorReason.OutOfRange,
                MinRetentionDays,
                MaxRetentionDays));
        }

        return errors;
    }
}
