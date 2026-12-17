using System.Diagnostics.CodeAnalysis;
using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Settings.Validations;

namespace WaveMP.Core.Settings.Services;

/// <summary>
/// Result of changing the settings of the trash: the saved settings or the errors why nothing was saved.
/// </summary>
public sealed record TrashSettingsResult(
    TrashSettings? Settings,
    IReadOnlyList<TrashSettingsValidationError> Errors)
{
    [MemberNotNullWhen(true, nameof(Settings))]
    public bool IsSuccess => Settings is not null;

    public static TrashSettingsResult Success(TrashSettings settings)
    {
        return new TrashSettingsResult(settings, []);
    }

    public static TrashSettingsResult Failure(IReadOnlyList<TrashSettingsValidationError> errors)
    {
        return new TrashSettingsResult(null, errors);
    }
}
