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
    /// Whether the template is an absolute http or https address without user name, with
    /// <see cref="QueryPlaceholder"/> only after its host, with no whitespace, control or format characters, at most
    /// <see cref="MaxUrlTemplateLength"/> characters long.
    /// </summary>
    public static bool IsValidUrlTemplate(string? template)
    {
        return UrlTemplateProblemOf(template) is null;
    }

    /// <summary>
    /// The first rule the address template breaks, in this order: empty, too long, whitespace, control or format
    /// characters, no placeholder, the placeholder in the user, host or port (or nothing after the host), not an
    /// absolute http or https address with a host and without user name; <c>null</c> when it is valid.
    /// </summary>
    public static SettingsErrorReason? UrlTemplateProblemOf(string? template)
    {
        if (string.IsNullOrWhiteSpace(template))
        {
            return SettingsErrorReason.Empty;
        }

        if (template.Length > MaxUrlTemplateLength)
        {
            return SettingsErrorReason.TooLong;
        }

        if (template.Any(char.IsWhiteSpace))
        {
            return SettingsErrorReason.Whitespace;
        }

        if (template.Any(IsControlOrFormat))
        {
            return SettingsErrorReason.ControlCharacters;
        }

        if (!template.Contains(QueryPlaceholder, StringComparison.Ordinal))
        {
            return SettingsErrorReason.QueryMissing;
        }

        if (HasPlaceholderInAuthority(template))
        {
            return SettingsErrorReason.QueryInHost;
        }

        string example = template.Replace(QueryPlaceholder, "query", StringComparison.Ordinal);
        bool valid = Uri.TryCreate(example, UriKind.Absolute, out Uri? uri)
            && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
            && uri.UserInfo.Length == 0
            && uri.Host.Length > 0;
        return valid ? null : SettingsErrorReason.Invalid;
    }

    /// <summary>
    /// Control and format characters (for example a null character, DEL, a zero width space or a soft hyphen)
    /// never belong into an address.
    /// </summary>
    private static bool IsControlOrFormat(char character)
    {
        return char.IsControl(character)
            || CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.Format;
    }

    /// <summary>
    /// Whether a placeholder lies in the authority (user, host and port) of an address with "://", or the address
    /// has nothing after its authority; then the search terms could choose the server the link leads to. The
    /// authority ends at the first /, ? or # after "://". Addresses without "://" are left to the check of the form.
    /// </summary>
    private static bool HasPlaceholderInAuthority(string template)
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
            return true;
        }

        string authority = template[authorityStart..authorityEnd];
        return authority.Contains(QueryPlaceholder, StringComparison.Ordinal);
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

        SettingsErrorReason? problem = UrlTemplateProblemOf(entry.UrlTemplate);
        if (problem is { } reason)
        {
            errors.Add(new(
                index,
                SearchServiceSettingsField.UrlTemplate,
                reason,
                reason == SettingsErrorReason.TooLong ? MaxUrlTemplateLength : null));
        }
    }
}
