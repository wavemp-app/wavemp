using WaveMP.Data.Texts;

namespace WaveMP.Core.Settings.Groups;

/// <summary>
/// The placeholder genres of the library (<see cref="LibrarySettings.PlaceholderGenres"/>): genres that say nothing
/// about the music, such as "Music" or "Unknown". A track with such a genre, or with an empty one, has an unknown
/// genre. Genres are compared by their normalized names (<see cref="NameKeys"/>), like the genres of the library.
/// </summary>
public static class PlaceholderGenres
{
    /// <summary>
    /// Longest entry, like the longest genre of the library.
    /// </summary>
    public const int MaxLength = 128;

    /// <summary>
    /// The placeholders of a new installation: what common tag tools write for a missing genre.
    /// </summary>
    public static IReadOnlyList<string> Defaults { get; } =
        ["Music", "Other", "Unknown", "Misc", "Default", "None"];

    /// <summary>
    /// The normalized names of the placeholders of the settings.
    /// </summary>
    public static IReadOnlySet<string> KeysOf(LibrarySettings settings)
    {
        return KeysOf(settings.PlaceholderGenres);
    }

    /// <summary>
    /// The normalized names of placeholders; entries without content are left out.
    /// </summary>
    public static IReadOnlySet<string> KeysOf(IEnumerable<string> placeholders)
    {
        return placeholders.Select(NameKeys.Of).OfType<string>().ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>
    /// Whether a genre counts as unknown: empty, without content or one of the placeholders.
    /// </summary>
    public static bool IsUnknown(string? genre, IReadOnlySet<string> keys)
    {
        return NameKeys.Of(genre) is not { } key || keys.Contains(key);
    }
}
