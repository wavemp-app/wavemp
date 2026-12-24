using System.Text.RegularExpressions;

namespace WaveMP.Core.Playlists.Imports;

/// <summary>
/// Artist and title of a song that a playlist names only by its file, and of display texts such as
/// "Artist - Title".
/// </summary>
internal static partial class ImportedFileNames
{
    /// <summary>
    /// Artist and title of the file name of a path or address: "Artist - Title", or the title alone; a track number at
    /// the start (e.g. "01 - " or "01. ") is left out.
    /// </summary>
    public static (string? Artist, string? Title) FromPath(string? path)
    {
        string? name = ImportTexts.FileNameOf(path);
        if (name is null)
        {
            return (null, null);
        }

        string withoutNumber = TrackNumberPattern().Replace(name, string.Empty);
        return SplitDisplay(withoutNumber.Length > 0 ? withoutNumber : name);
    }

    /// <summary>
    /// Artist and title of a display text "Artist - Title"; without the separator the whole text is the title.
    /// </summary>
    public static (string? Artist, string? Title) SplitDisplay(string? display)
    {
        if (display is null)
        {
            return (null, null);
        }

        int separator = display.IndexOf(" - ", StringComparison.Ordinal);
        if (separator > 0)
        {
            string? artist = ImportTexts.Clean(display[..separator]);
            string? title = ImportTexts.Clean(display[(separator + 3)..]);
            if (artist is not null && title is not null)
            {
                return (artist, title);
            }
        }

        return (null, ImportTexts.Clean(display));
    }

    [GeneratedRegex(@"^\d{1,3}(\s*[-._)]\s*|\s+)", RegexOptions.CultureInvariant)]
    private static partial Regex TrackNumberPattern();
}
