using System.Globalization;
using System.Xml;

namespace WaveMP.Core.Playlists.Imports;

/// <summary>
/// Reads the XML export of the library of the Apple music app (File, Library, Export Library): a property list whose
/// dictionary "Tracks" holds the songs by their id ("Name", "Artist", "Album", "Total Time" in milliseconds,
/// "Location") and whose array "Playlists" holds the playlists ("Name", "Playlist Items" with the "Track ID" of each
/// song). The library itself ("Master"), the playlists of the app ("Distinguished Kind", e.g. Music or Purchased),
/// folders and hidden playlists are left out; smart playlists come with the songs they held at the export. The file
/// is read as it streams by, its document type is ignored and nothing outside it is loaded.
/// </summary>
internal static class AppleMusicLibraryParser
{
    /// <summary>
    /// Whether the text is a property list with the songs of a library.
    /// </summary>
    public static bool Recognizes(string text)
    {
        int length = Math.Min(text.Length, 4096);
        ReadOnlySpan<char> start = text.AsSpan(0, length);
        return start.Contains("<plist", StringComparison.Ordinal)
            && (start.Contains("<key>Tracks</key>", StringComparison.Ordinal)
                || start.Contains("<key>Major Version</key>", StringComparison.Ordinal)
                || start.Contains("<key>Application Version</key>", StringComparison.Ordinal));
    }

    /// <summary>
    /// The playlists of the export; <c>null</c> if it is no valid property list.
    /// </summary>
    public static IReadOnlyList<ImportedPlaylist>? Parse(string text)
    {
        try
        {
            return ParseInternal(text);
        }
        catch (XmlException)
        {
            return null;
        }
    }

    private static List<ImportedPlaylist>? ParseInternal(string text)
    {
        XmlReaderSettings settings = new()
        {
            DtdProcessing = DtdProcessing.Ignore,
            XmlResolver = null,
            IgnoreComments = true,
            IgnoreWhitespace = true,
            IgnoreProcessingInstructions = true,
        };
        using StringReader input = new(text);
        using var reader = XmlReader.Create(input, settings);
        if (!reader.ReadToFollowing("plist") || !reader.ReadToDescendant("dict"))
        {
            return null;
        }

        Dictionary<long, ImportedSong> songs = [];
        List<Dictionary<string, object?>> playlists = [];
        foreach ((string key, XmlReader value) in DictionaryEntries(reader))
        {
            if (key == "Tracks" && value.LocalName == "dict")
            {
                foreach ((string id, XmlReader track) in DictionaryEntries(value))
                {
                    object? properties = ReadValue(track);
                    if (long.TryParse(id, NumberStyles.Integer, CultureInfo.InvariantCulture, out long trackId)
                        && properties is Dictionary<string, object?> trackProperties
                        && SongOf(trackProperties) is { } song)
                    {
                        songs[trackId] = song;
                    }
                }
            }
            else if (key == "Playlists" && value.LocalName == "array" && ReadValue(value) is List<object?> items)
            {
                playlists.AddRange(items.OfType<Dictionary<string, object?>>());
            }
            else
            {
                value.Skip();
            }
        }

        List<ImportedPlaylist> result = [];
        foreach (Dictionary<string, object?> playlist in playlists.Where(IsOwnPlaylist))
        {
            string? name = ImportTexts.Clean(playlist.GetValueOrDefault("Name") as string);
            if (name is null || playlist.GetValueOrDefault("Playlist Items") is not List<object?> entries)
            {
                continue;
            }

            List<ImportedSong> playlistSongs = [.. entries
                .OfType<Dictionary<string, object?>>()
                .Select(entry => entry.GetValueOrDefault("Track ID"))
                .OfType<long>()
                .Where(songs.ContainsKey)
                .Select(id => songs[id])];
            if (playlistSongs.Count > 0)
            {
                result.Add(new ImportedPlaylist(name, playlistSongs));
            }
        }

        return result;
    }

    private static bool IsOwnPlaylist(Dictionary<string, object?> playlist)
    {
        return !IsTrue(playlist, "Master")
            && !IsTrue(playlist, "Folder")
            && !playlist.ContainsKey("Distinguished Kind")
            && !(playlist.GetValueOrDefault("Visible") is false);
    }

    private static bool IsTrue(Dictionary<string, object?> dictionary, string key)
    {
        return dictionary.GetValueOrDefault(key) is true;
    }

    private static ImportedSong? SongOf(Dictionary<string, object?> track)
    {
        if (ImportTexts.Clean(track.GetValueOrDefault("Name") as string) is not { } title)
        {
            return null;
        }

        string? artist = ImportTexts.Clean(track.GetValueOrDefault("Artist") as string);
        TimeSpan? duration = track.GetValueOrDefault("Total Time") is long milliseconds && milliseconds > 0
            ? TimeSpan.FromMilliseconds(milliseconds)
            : null;
        return new ImportedSong(
            title,
            artist is null ? [] : [artist],
            ImportTexts.Clean(track.GetValueOrDefault("Album") as string),
            duration,
            track.GetValueOrDefault("Location") as string);
    }

    /// <summary>
    /// The entries of the dictionary the reader stands on: each key with the reader on the start of its value. The
    /// caller must read or skip every value; the reader ends after the dictionary.
    /// </summary>
    private static IEnumerable<(string Key, XmlReader Value)> DictionaryEntries(XmlReader reader)
    {
        if (reader.IsEmptyElement)
        {
            reader.Read();
            yield break;
        }

        int depth = reader.Depth;
        reader.Read();
        while (!reader.EOF && reader.Depth > depth)
        {
            if (reader.NodeType != XmlNodeType.Element || reader.LocalName != "key")
            {
                reader.Skip();
                continue;
            }

            string key = reader.ReadElementContentAsString();
            while (reader.NodeType != XmlNodeType.Element && reader.Depth > depth && !reader.EOF)
            {
                reader.Read();
            }

            if (reader.Depth <= depth || reader.EOF)
            {
                break;
            }

            yield return (key, reader);
        }

        if (reader.NodeType == XmlNodeType.EndElement && reader.Depth == depth)
        {
            reader.Read();
        }
    }

    /// <summary>
    /// The value the reader stands on: a dictionary, an array, a text, an integer or a truth value; dates, data and
    /// numbers with a fraction are read as text. The reader ends after the value.
    /// </summary>
    private static object? ReadValue(XmlReader reader)
    {
        switch (reader.LocalName)
        {
            case "dict":
                Dictionary<string, object?> dictionary = new(StringComparer.Ordinal);
                foreach ((string key, XmlReader value) in DictionaryEntries(reader))
                {
                    dictionary[key] = ReadValue(value);
                }

                return dictionary;
            case "array":
                List<object?> array = [];
                if (reader.IsEmptyElement)
                {
                    reader.Read();
                    return array;
                }

                int depth = reader.Depth;
                reader.Read();
                while (!reader.EOF && reader.Depth > depth)
                {
                    if (reader.NodeType == XmlNodeType.Element)
                    {
                        array.Add(ReadValue(reader));
                    }
                    else
                    {
                        reader.Read();
                    }
                }

                if (reader.NodeType == XmlNodeType.EndElement && reader.Depth == depth)
                {
                    reader.Read();
                }

                return array;
            case "true":
                reader.Skip();
                return true;
            case "false":
                reader.Skip();
                return false;
            case "integer":
                string number = reader.ReadElementContentAsString();
                return long.TryParse(number, NumberStyles.Integer, CultureInfo.InvariantCulture, out long integer)
                    ? integer
                    : null;
            default:
                return reader.IsEmptyElement ? Empty(reader) : reader.ReadElementContentAsString();
        }
    }

    private static string Empty(XmlReader reader)
    {
        reader.Read();
        return string.Empty;
    }
}
