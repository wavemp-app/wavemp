using WaveMP.Core.Settings.Groups;

namespace WaveMP.Core.Settings.Validations;

/// <summary>
/// Checks the settings of the import folder before they are saved.
/// </summary>
public static class ImportFolderSettingsValidator
{
    public const int MinPollingIntervalSeconds = 10;
    public const int MaxPollingIntervalSeconds = 3600;

    /// <summary>
    /// All errors of the settings; an empty list means they are valid.
    /// </summary>
    public static IReadOnlyList<ImportFolderSettingsValidationError> Validate(ImportFolderSettings settings)
    {
        List<ImportFolderSettingsValidationError> errors = [];
        if (settings.PollingIntervalSeconds is < MinPollingIntervalSeconds or > MaxPollingIntervalSeconds)
        {
            errors.Add(new(
                ImportFolderSettingsField.PollingIntervalSeconds,
                SettingsErrorReason.OutOfRange,
                MinPollingIntervalSeconds,
                MaxPollingIntervalSeconds));
        }

        if (!Enum.IsDefined(settings.DuplicateHandling))
        {
            errors.Add(new(ImportFolderSettingsField.DuplicateHandling, SettingsErrorReason.Invalid));
        }

        return errors;
    }
}
