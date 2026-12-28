using System.Globalization;
using WaveMP.Core.Settings.Groups;

namespace WaveMP.Core.Settings.Validations;

/// <summary>
/// Normalizes and checks the settings of "Search on ..." before they are saved.
/// </summary>
public static class SearchServiceSettingsValidator
{
    /// <summary>
    /// The placeholder of an address template that stands for the search terms.
    /// </summary>
    public const string QueryPlaceholder = "{query}";

    public const int MaxCustomServices = 20;
    public const int MaxNameLength = 100;
    public const int MaxUrlTemplateLength = 2048;

    /// <summary>
    /// The settings as they are stored: names and templates of own services trimmed, the default services without
    /// them, and every default service the list does not name added at its end, shown.
    /// </summary>
    public static SearchServiceSettings Normalize(SearchServiceSettings settings)
    {
        List<SearchServiceEntry> services = [];
        foreach (SearchServiceEntry? entry in settings.Services ?? [])
        {
            if (entry is null)
            {
                continue;
            }

            services.Add(entry.Service == SearchService.Custom
                ? new SearchServiceEntry
                {
                    Service = SearchService.Custom,
                    Name = entry.Name?.Trim() ?? string.Empty,
                    UrlTemplate = entry.UrlTemplate?.Trim() ?? string.Empty,
                    Hidden = entry.Hidden,
                }
                : new SearchServiceEntry { Service = entry.Service, Hidden = entry.Hidden });
        }

        foreach (SearchService service in SearchServiceSettings.DefaultServices)
        {
            if (!services.Any(entry => entry.Service == service))
            {
                services.Add(new SearchServiceEntry { Service = service });
            }
        }

        return new SearchServiceSettings { Services = services };
    }

    /// <summary>
    /// All errors of the settings; an empty list means they are valid.
    /// </summary>
    public static IReadOnlyList<SearchServiceSettingsValidationError> Validate(SearchServiceSettings settings)
    {
        List<SearchServiceSettingsValidationError> errors = [];
        IReadOnlyList<SearchServiceEntry> services = settings.Services;
        if (services.Count(entry => entry.Service == SearchService.Custom) > MaxCustomServices)
        {
            errors.Add(new(
                null,
                SearchServiceSettingsField.Services,
                SettingsErrorReason.TooMany,
                MaxCustomServices));
        }

        HashSet<SearchService> named = [];
        for (int index = 0; index < services.Count; index++)
        {
            SearchServiceEntry entry = services[index];
            if (!Enum.IsDefined(entry.Service))
            {
                errors.Add(new(index, SearchServiceSettingsField.Service, SettingsErrorReason.Invalid));
            }
            else if (entry.Service == SearchService.Custom)
            {
                ValidateCustom(index, entry, errors);
            }
            else if (!named.Add(entry.Service))
            {
                errors.Add(new(index, SearchServiceSettingsField.Service, SettingsErrorReason.Overlap));
            }
        }

        return errors;
    }

    /// <summary>
    /// An absolute http or https address without user name that contains <see cref="QueryPlaceholder"/> only after
    /// its host (in the path, the query or the fragment), with no whitespace, control or format characters, at most
    /// <see cref="MaxUrlTemplateLength"/> characters long.
    /// </summary>
    public static bool IsValidUrlTemplate(string? template)
    {
        if (template is not { Length: > 0 and <= MaxUrlTemplateLength }
            || !template.Contains(QueryPlaceholder, StringComparison.Ordinal)
            || template.Any(IsForbiddenCharacter)
            || !HasPlaceholdersAfterAuthority(template))
        {
            return false;
        }

        string example = template.Replace(QueryPlaceholder, "query", StringComparison.Ordinal);
        return Uri.TryCreate(example, UriKind.Absolute, out Uri? uri)
            && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
            && uri.UserInfo.Length == 0
            && uri.Host.Length > 0;
    }

    /// <summary>
    /// Whitespace, control and format characters (for example a line break, a tab, a zero width space or a line
    /// separator) never belong into an address.
    /// </summary>
    private static bool IsForbiddenCharacter(char character)
    {
        return char.IsWhiteSpace(character)
            || char.IsControl(character)
            || CharUnicodeInfo.GetUnicodeCategory(character) is UnicodeCategory.Format
                or UnicodeCategory.LineSeparator
                or UnicodeCategory.ParagraphSeparator;
    }

    /// <summary>
    /// Whether every placeholder lies after the authority (user, host and port) of the address, so the search terms
    /// can never choose the server the link leads to. The authority ends at the first /, ? or # after "//".
    /// </summary>
    private static bool HasPlaceholdersAfterAuthority(string template)
    {
        int separator = template.IndexOf("://", StringComparison.Ordinal);
        if (separator < 0)
        {
            return false;
        }

        int authorityStart = separator + 3;
        int authorityEnd = template.IndexOfAny(['/', '?', '#'], authorityStart);
        if (authorityEnd < 0)
        {
            return false;
        }

        string authority = template[authorityStart..authorityEnd];
        return !authority.Contains(QueryPlaceholder, StringComparison.Ordinal);
    }

    private static void ValidateCustom(
        int index,
        SearchServiceEntry entry,
        List<SearchServiceSettingsValidationError> errors)
    {
        string name = entry.Name ?? string.Empty;
        if (string.IsNullOrWhiteSpace(name))
        {
            errors.Add(new(index, SearchServiceSettingsField.Name, SettingsErrorReason.Empty));
        }
        else if (name.Length > MaxNameLength)
        {
            errors.Add(new(index, SearchServiceSettingsField.Name, SettingsErrorReason.TooLong, MaxNameLength));
        }

        string template = entry.UrlTemplate ?? string.Empty;
        if (string.IsNullOrWhiteSpace(template))
        {
            errors.Add(new(index, SearchServiceSettingsField.UrlTemplate, SettingsErrorReason.Empty));
        }
        else if (template.Length > MaxUrlTemplateLength)
        {
            errors.Add(new(
                index,
                SearchServiceSettingsField.UrlTemplate,
                SettingsErrorReason.TooLong,
                MaxUrlTemplateLength));
        }
        else if (!IsValidUrlTemplate(template))
        {
            errors.Add(new(index, SearchServiceSettingsField.UrlTemplate, SettingsErrorReason.Invalid));
        }
    }
}
