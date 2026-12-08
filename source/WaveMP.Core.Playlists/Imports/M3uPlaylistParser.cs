using System.Globalization;
using System.Text.RegularExpressions;

namespace WaveMP.Core.Playlists.Imports;

/// <summary>
/// Reads M3U and M3U8 playlists: every line that is no comment is a song (a path or address). An <c>#EXTINF</c> line
/// before it gives the duration and "Artist - Title"; <c>#EXTART</c> and <c>#EXTALB</c> give artist and album, and
/// <c>#PLAYLIST</c> the name. Without <c>#EXTINF</c>, artist and title come from the file name ("Artist - Title.mp3",
/// a track number at its start is left out).
/// </summary>
internal static partial class M3uPlaylistParser
{
    /// <summary>
    /// Whether the text looks like an M3U playlist: it starts with <c>#EXTM3U</c>, or its first line that is not
    /// empty is an <c>#EXTINF</c> line or names a file with a media extension.
    /// </summary>
    public static bool Recognizes(string text)
    {
        string? first = Lines(text).FirstOrDefault(line => line.Length > 0);
        if (first is null)
        {
            return false;
        }

        return first.StartsWith("#EXTM3U", StringComparison.OrdinalIgnoreCase)
            || first.StartsWith("#EXTINF", StringComparison.OrdinalIgnoreCase)
            || MediaPathPattern().IsMatch(first);
    }

    public static ImportedPlaylist Parse(string text, string defaultName)
    {
        List<ImportedSong> songs = [];
        string name = defaultName;
        (TimeSpan? Duration, string? Artist, string? Title)? info = null;
        string? artist = null;
        string? album = null;
        foreach (string line in Lines(text))
        {
            if (line.Length == 0)
            {
                continue;
            }

            if (line.StartsWith('#'))
            {
                if (Directive(line, "#PLAYLIST:") is { } playlist && ImportTexts.Clean(playlist) is { } named)
                {
                    name = named;
                }
                else if (Directive(line, "#EXTINF:") is { } extinf)
                {
                    info = ParseInfo(extinf);
                }
                else if (Directive(line, "#EXTART:") is { } extart)
                {
                    artist = ImportTexts.Clean(extart);
                }
                else if (Directive(line, "#EXTALB:") is { } extalb)
                {
                    album = ImportTexts.Clean(extalb);
                }

                continue;
            }

            (string? fileArtist, string? fileTitle) = FromFileName(ImportTexts.FileNameOf(line));
            string? songArtist = info?.Artist ?? artist ?? fileArtist;
            string? title = info?.Title ?? fileTitle;
            if (title is not null)
            {
                songs.Add(new ImportedSong(
                    title,
                    songArtist is null ? [] : [songArtist],
                    album,
                    info?.Duration,
                    line));
            }

            info = null;
            artist = null;
            album = null;
        }

        return new ImportedPlaylist(name, songs);
    }

    private static IEnumerable<string> Lines(string text)
    {
        return text.Split(['\r', '\n'], StringSplitOptions.None).Select(line => line.Trim());
    }

    private static string? Directive(string line, string prefix)
    {
        return line.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ? line[prefix.Length..] : null;
    }

    /// <summary>
    /// The duration and "Artist - Title" of an <c>#EXTINF</c> line, e.g. <c>123,Artist - Title</c> or
    /// <c>-1 tvg-name="x",Title</c>; the attributes before the comma are skipped.
    /// </summary>
    private static (TimeSpan? Duration, string? Artist, string? Title) ParseInfo(string value)
    {
        int comma = value.IndexOf(',', StringComparison.Ordinal);
        string head = comma >= 0 ? value[..comma] : value;
        string display = comma >= 0 ? value[(comma + 1)..] : string.Empty;
        Match seconds = SecondsPattern().Match(head);
        TimeSpan? duration = seconds.Success
            && double.TryParse(seconds.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed)
            && parsed > 0
                ? TimeSpan.FromSeconds(parsed)
                : null;
        (string? artist, string? title) = SplitDisplay(display);
        return (duration, artist, title);
    }

    /// <summary>
    /// Artist and title of a file name: "Artist - Title", or the title alone; a track number at the start (e.g.
    /// "01 - " or "01. ") is left out.
    /// </summary>
    private static (string? Artist, string? Title) FromFileName(string? name)
    {
        if (name is null)
        {
            return (null, null);
        }

        string withoutNumber = TrackNumberPattern().Replace(name, string.Empty);
        return SplitDisplay(withoutNumber.Length > 0 ? withoutNumber : name);
    }

    private static (string? Artist, string? Title) SplitDisplay(string display)
    {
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

    [GeneratedRegex(@"^-?\d+(\.\d+)?", RegexOptions.CultureInvariant)]
    private static partial Regex SecondsPattern();

    [GeneratedRegex(@"^\d{1,3}(\s*[-._)]\s*|\s+)", RegexOptions.CultureInvariant)]
    private static partial Regex TrackNumberPattern();

    [GeneratedRegex(
        @"\.(mp3|flac|ogg|oga|opus|m4a|aac|wav|wma|aiff?|ape|wv|mp4|m4v|mkv|webm|avi|mov)$",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex MediaPathPattern();
}
