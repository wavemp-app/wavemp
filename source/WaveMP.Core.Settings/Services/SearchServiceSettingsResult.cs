using System.Diagnostics.CodeAnalysis;
using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Settings.Validations;

namespace WaveMP.Core.Settings.Services;

/// <summary>
/// Result of changing the settings of "Search on ...": the saved settings or the errors why nothing was saved.
/// </summary>
public sealed record SearchServiceSettingsResult(
    SearchServiceSettings? Settings,
    IReadOnlyList<SearchServiceSettingsValidationError> Errors)
{
    [MemberNotNullWhen(true, nameof(Settings))]
    public bool IsSuccess => Settings is not null;

    public static SearchServiceSettingsResult Success(SearchServiceSettings settings)
    {
        return new SearchServiceSettingsResult(settings, []);
    }

    public static SearchServiceSettingsResult Failure(IReadOnlyList<SearchServiceSettingsValidationError> errors)
    {
        return new SearchServiceSettingsResult(null, errors);
    }
}
