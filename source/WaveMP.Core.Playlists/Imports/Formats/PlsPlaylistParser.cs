using System.Globalization;

namespace WaveMP.Core.Playlists.Imports.Formats;

/// <summary>
/// Reads PLS playlists of Winamp and other players: an INI file with the section <c>[playlist]</c> and the keys
/// <c>File1</c>, <c>Title1</c> (often "Artist - Title") and <c>Length1</c> (seconds, -1 if unknown) per song, in the
/// order of their numbers. A song without title takes artist and title from its file name.
/// </summary>
internal static class PlsPlaylistParser
{
    public static bool Recognizes(string text)
    {
        string? first = Lines(text).FirstOrDefault(line => line.Length > 0 && !line.StartsWith(';'));
        return first is not null && first.Equals("[playlist]", StringComparison.OrdinalIgnoreCase);
    }

    public static ImportedPlaylist Parse(string text, string defaultName)
    {
        Dictionary<int, (string? File, string? Title, string? Length)> entries = [];
        string? name = null;
        foreach (string line in Lines(text))
        {
            int equals = line.IndexOf('=', StringComparison.Ordinal);
            if (equals <= 0 || line.StartsWith(';') || line.StartsWith('['))
            {
                continue;
            }

            string key = line[..equals].Trim();
            string value = line[(equals + 1)..].Trim();
            if (key.Equals("X-GNOME-Title", StringComparison.OrdinalIgnoreCase)
                || key.Equals("PlaylistName", StringComparison.OrdinalIgnoreCase))
            {
                name = value;
                continue;
            }

            foreach (string prefix in (string[])["File", "Title", "Length"])
            {
                if (key.Length > prefix.Length
                    && key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                    && int.TryParse(
                        key[prefix.Length..],
                        NumberStyles.None,
                        CultureInfo.InvariantCulture,
                        out int number))
                {
                    (string? File, string? Title, string? Length) entry = entries.GetValueOrDefault(number);
                    entries[number] = prefix switch
                    {
                        "File" => entry with { File = value },
                        "Title" => entry with { Title = value },
                        _ => entry with { Length = value },
                    };
                }
            }
        }

        IEnumerable<ImportedSong?> songs = entries
            .Where(pair => pair.Value.File is not null)
            .OrderBy(pair => pair.Key)
            .Select(pair => ImportedSongs.Of(
                pair.Value.Title,
                null,
                null,
                ImportedSongs.Seconds(pair.Value.Length),
                pair.Value.File,
                true));
        return ImportedSongs.Playlist(name, defaultName, songs);
    }

    private static IEnumerable<string> Lines(string text)
    {
        return text.Split(['\r', '\n'], StringSplitOptions.None).Select(line => line.Trim().TrimStart('﻿'));
    }
}
