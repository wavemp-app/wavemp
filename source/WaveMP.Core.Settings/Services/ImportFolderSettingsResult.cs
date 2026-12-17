using System.Diagnostics.CodeAnalysis;
using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Settings.Validations;

namespace WaveMP.Core.Settings.Services;

/// <summary>
/// Result of changing the settings of the import folder: the saved settings or the errors why nothing was saved.
/// </summary>
public sealed record ImportFolderSettingsResult(
    ImportFolderSettings? Settings,
    IReadOnlyList<ImportFolderSettingsValidationError> Errors)
{
    [MemberNotNullWhen(true, nameof(Settings))]
    public bool IsSuccess => Settings is not null;

    public static ImportFolderSettingsResult Success(ImportFolderSettings settings)
    {
        return new ImportFolderSettingsResult(settings, []);
    }

    public static ImportFolderSettingsResult Failure(IReadOnlyList<ImportFolderSettingsValidationError> errors)
    {
        return new ImportFolderSettingsResult(null, errors);
    }
}
