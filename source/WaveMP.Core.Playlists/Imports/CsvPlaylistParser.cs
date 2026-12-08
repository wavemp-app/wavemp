using System.Globalization;
using System.Text;
using WaveMP.Data.Texts;

namespace WaveMP.Core.Playlists.Imports;

/// <summary>
/// Reads playlists from a table with a header line, as the common playlist export tools write them: the columns are
/// found by their names (e.g. "Track Name", "Title" or "Song" for the title, "Artist Name(s)" or "Artist" for the
/// artists, "Album Name" or "Album", "Track Duration (ms)", "Duration" or "Time", and "Playlist" or "Playlist name"),
/// without regard to case, spaces and punctuation. The separator is a comma, a semicolon or a tab, whichever the header
/// line uses most; fields may be quoted. With a playlist column, every playlist it names becomes a playlist of its own
/// in the order of their first song. A table without a title column is not read.
/// </summary>
internal static class CsvPlaylistParser
{
    private static readonly string[] _titleColumns =
        ["trackname", "title", "songname", "song", "tracktitle", "songtitle", "name", "track"];

    private static readonly string[] _artistColumns =
        ["artistnames", "artistname", "artist", "artists", "trackartist", "trackartists", "performer"];

    private static readonly string[] _albumColumns = ["albumname", "album", "albumtitle", "release"];

    private static readonly string[] _durationColumns =
        ["trackdurationms", "durationms", "duration", "length", "time", "tracklength", "tracktime"];

    private static readonly string[] _playlistColumns = ["playlistname", "playlist"];

    /// <summary>
    /// The playlists of the table; <c>null</c> if it has no header line with a title column.
    /// </summary>
    public static IReadOnlyList<ImportedPlaylist>? Parse(string text, string defaultName)
    {
        char separator = SeparatorOf(text);
        List<List<string>> rows = Rows(text, separator);
        if (rows.Count == 0)
        {
            return null;
        }

        List<string> header = [.. rows[0].Select(ColumnKey)];
        int title = IndexOf(header, _titleColumns);
        if (title < 0)
        {
            return null;
        }

        int artist = IndexOf(header, _artistColumns);
        int album = IndexOf(header, _albumColumns);
        int duration = IndexOf(header, _durationColumns);
        int playlist = IndexOf(header, _playlistColumns);
        bool milliseconds = duration >= 0 && header[duration].EndsWith("ms", StringComparison.Ordinal);

        List<string> order = [];
        Dictionary<string, List<ImportedSong>> playlists = new(StringComparer.Ordinal);
        foreach (List<string> row in rows.Skip(1))
        {
            if (ImportTexts.Clean(Field(row, title)) is not { } songTitle)
            {
                continue;
            }

            string? songArtist = ImportTexts.Clean(Field(row, artist));
            ImportedSong song = new(
                songTitle,
                songArtist is null ? [] : [songArtist],
                ImportTexts.Clean(Field(row, album)),
                ParseDuration(Field(row, duration), milliseconds));
            string name = ImportTexts.Clean(Field(row, playlist)) ?? defaultName;
            if (!playlists.TryGetValue(name, out List<ImportedSong>? songs))
            {
                playlists[name] = songs = [];
                order.Add(name);
            }

            songs.Add(song);
        }

        return [.. order.Select(name => new ImportedPlaylist(name, playlists[name]))];
    }

    /// <summary>
    /// The duration of a field: milliseconds for a column in milliseconds, "[h:]m:ss", or seconds (a number of more
    /// than 10000 counts as milliseconds).
    /// </summary>
    internal static TimeSpan? ParseDuration(string? value, bool milliseconds)
    {
        string? text = value?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        if (text.Contains(':', StringComparison.Ordinal))
        {
            string[] parts = text.Split(':');
            double total = 0;
            foreach (string part in parts)
            {
                if (!double.TryParse(part, NumberStyles.Float, CultureInfo.InvariantCulture, out double number)
                    || number < 0)
                {
                    return null;
                }

                total = (total * 60) + number;
            }

            return total > 0 ? TimeSpan.FromSeconds(total) : null;
        }

        if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double amount) || amount <= 0)
        {
            return null;
        }

        return milliseconds || amount > 10_000 ? TimeSpan.FromMilliseconds(amount) : TimeSpan.FromSeconds(amount);
    }

    private static string ColumnKey(string name)
    {
        return NameKeys.Of(name) ?? string.Empty;
    }

    private static int IndexOf(List<string> header, string[] names)
    {
        foreach (string name in names)
        {
            int index = header.IndexOf(name);
            if (index >= 0)
            {
                return index;
            }
        }

        return -1;
    }

    private static string? Field(List<string> row, int index)
    {
        return index >= 0 && index < row.Count ? row[index] : null;
    }

    /// <summary>
    /// The separator the header line uses most outside quotes: comma, semicolon or tab.
    /// </summary>
    private static char SeparatorOf(string text)
    {
        Dictionary<char, int> counts = new() { [','] = 0, [';'] = 0, ['\t'] = 0 };
        bool quoted = false;
        foreach (char character in text)
        {
            if (character == '"')
            {
                quoted = !quoted;
            }
            else if (!quoted && (character == '\n' || character == '\r'))
            {
                break;
            }
            else if (!quoted && counts.ContainsKey(character))
            {
                counts[character]++;
            }
        }

        return counts.OrderByDescending(pair => pair.Value).ThenBy(pair => pair.Key == ',' ? 0 : 1).First().Key;
    }

    /// <summary>
    /// The rows of the table (RFC 4180): fields in double quotes may contain separators, line breaks and doubled
    /// quotes. Empty lines are left out.
    /// </summary>
    private static List<List<string>> Rows(string text, char separator)
    {
        List<List<string>> rows = [];
        List<string> row = [];
        StringBuilder field = new();
        bool quoted = false;
        for (int index = 0; index < text.Length; index++)
        {
            char character = text[index];
            if (quoted)
            {
                if (character == '"' && index + 1 < text.Length && text[index + 1] == '"')
                {
                    field.Append('"');
                    index++;
                }
                else if (character == '"')
                {
                    quoted = false;
                }
                else
                {
                    field.Append(character);
                }
            }
            else if (character == '"' && field.Length == 0)
            {
                quoted = true;
            }
            else if (character == separator)
            {
                row.Add(field.ToString());
                field.Clear();
            }
            else if (character is '\r' or '\n')
            {
                if (character == '\r' && index + 1 < text.Length && text[index + 1] == '\n')
                {
                    index++;
                }

                EndRow();
            }
            else
            {
                field.Append(character);
            }
        }

        EndRow();
        return rows;

        void EndRow()
        {
            row.Add(field.ToString());
            field.Clear();
            if (row.Any(value => value.Length > 0))
            {
                rows.Add(row);
            }

            row = [];
        }
    }
}
