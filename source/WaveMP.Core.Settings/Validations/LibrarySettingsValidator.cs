using System.Text.RegularExpressions;
using WaveMP.Core.Settings.Groups;
using WaveMP.Data.Texts;

namespace WaveMP.Core.Settings.Validations;

/// <summary>
/// Normalizes and checks the library settings before they are saved.
/// </summary>
public static partial class LibrarySettingsValidator
{
    public const int MinScanIntervalMinutes = 15;
    public const int MaxScanIntervalMinutes = 1440;
    public const int MaxEntries = 50;

    /// <summary>
    /// Trims the list entries, removes a leading dot of extensions, writes them in lower case and removes empty and
    /// duplicate entries; the order of the other entries stays. Placeholder genres keep their spelling; of entries with
    /// the same normalized name (see <see cref="PlaceholderGenres"/>) the first one stays.
    /// </summary>
    public static LibrarySettings Normalize(LibrarySettings settings)
    {
        return new LibrarySettings
        {
            ScanIntervalMinutes = settings.ScanIntervalMinutes,
            FileWatcherEnabled = settings.FileWatcherEnabled,
            AudioExtensions = NormalizeList(settings.AudioExtensions),
            VideoExtensions = NormalizeList(settings.VideoExtensions),
            ImageExtensions = NormalizeList(settings.ImageExtensions),
            DownloadLyrics = settings.DownloadLyrics,
            SubsonicDownloads = settings.SubsonicDownloads,
            PlaceholderGenres = NormalizeGenres(settings.PlaceholderGenres),
        };
    }

    /// <summary>
    /// Checks normalized settings and returns all errors; an empty list means they are valid.
    /// </summary>
    public static IReadOnlyList<SettingsValidationError> Validate(LibrarySettings settings)
    {
        List<SettingsValidationError> errors = [];

        if (settings.ScanIntervalMinutes is < MinScanIntervalMinutes or > MaxScanIntervalMinutes)
        {
            errors.Add(new(
                LibrarySettingsField.ScanIntervalMinutes,
                SettingsErrorReason.OutOfRange,
                MinScanIntervalMinutes,
                MaxScanIntervalMinutes));
        }

        (LibrarySettingsField Field, IReadOnlyList<string> Values)[] extensionLists =
        [
            (LibrarySettingsField.AudioExtensions, settings.AudioExtensions),
            (LibrarySettingsField.VideoExtensions, settings.VideoExtensions),
            (LibrarySettingsField.ImageExtensions, settings.ImageExtensions),
        ];

        HashSet<string> earlierExtensions = new(StringComparer.Ordinal);
        foreach ((LibrarySettingsField field, IReadOnlyList<string> values) in extensionLists)
        {
            if (values.Count > MaxEntries)
            {
                errors.Add(new(field, SettingsErrorReason.TooMany, Maximum: MaxEntries));
            }
            else if (!values.All(value => ExtensionPattern().IsMatch(value)))
            {
                errors.Add(new(field, SettingsErrorReason.Invalid));
            }
            else if (values.Any(earlierExtensions.Contains) || values.Contains(LibrarySettings.LyricsExtension))
            {
                // An extension of an earlier list, or the extension of lyrics files, which is always part of the
                // library.
                errors.Add(new(field, SettingsErrorReason.Overlap));
            }

            earlierExtensions.UnionWith(values);
        }

        if (settings.PlaceholderGenres.Count > MaxEntries)
        {
            errors.Add(new(LibrarySettingsField.PlaceholderGenres, SettingsErrorReason.TooMany, Maximum: MaxEntries));
        }
        else if (settings.PlaceholderGenres.Any(genre => genre.Length > PlaceholderGenres.MaxLength))
        {
            errors.Add(new(
                LibrarySettingsField.PlaceholderGenres,
                SettingsErrorReason.TooLong,
                Maximum: PlaceholderGenres.MaxLength));
        }

        if (settings.AudioExtensions.Count == 0 && settings.VideoExtensions.Count == 0)
        {
            errors.Add(new(LibrarySettingsField.AudioExtensions, SettingsErrorReason.Empty));
            errors.Add(new(LibrarySettingsField.VideoExtensions, SettingsErrorReason.Empty));
        }

        return errors;
    }

    private static string[] NormalizeList(IReadOnlyList<string>? values)
    {
        return [.. (values ?? [])
            .Select(value => (value ?? string.Empty).Trim())
            .Select(value => value.TrimStart('.').Trim())
            .Select(value => value.ToLowerInvariant())
            .Where(value => value.Length > 0)
            .Distinct(StringComparer.Ordinal)];
    }

    private static string[] NormalizeGenres(IReadOnlyList<string>? values)
    {
        return [.. (values ?? [])
            .Select(value => string.Join(
                ' ',
                (value ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)))
            .Where(value => NameKeys.Of(value) is not null)
            .DistinctBy(value => NameKeys.Of(value), StringComparer.Ordinal)];
    }

    [GeneratedRegex("^[a-z0-9]{1,10}$", RegexOptions.CultureInvariant)]
    private static partial Regex ExtensionPattern();
}
