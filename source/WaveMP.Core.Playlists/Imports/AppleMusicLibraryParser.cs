using System.Globalization;
using System.Xml;

namespace WaveMP.Core.Playlists.Imports;

/// <summary>
/// Reads the XML export of the library of the Apple music app (File, Library, Export Library): a property list whose
/// dictionary "Tracks" holds the songs by their id ("Name", "Artist", "Album", "Total Time" in milliseconds,
/// "Location", "Rating" from 0 to 100, "Play Count", "Play Date UTC" and "Date Added") and whose array "Playlists"
/// holds the playlists ("Name", "Playlist Items" with the "Track ID" of each song). The library itself ("Master"),
/// the playlists of the app ("Distinguished Kind", e.g. Music or Purchased), folders and hidden playlists are left
/// out; smart playlists come with the songs they held at the export. The file is read as it streams by, its document
/// type is ignored and nothing outside it is loaded.
/// </summary>
internal static class AppleMusicLibraryParser
{
    /// <summary>
    /// The keys that mark a song of the export as no music: podcasts, films, TV shows and lectures.
    /// </summary>
    private static readonly string[] _notMusicKeys = ["Podcast", "Movie", "TV Show", "iTunesU"];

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
        if (ParseLibrary(text) is not { } library)
        {
            return null;
        }

        var songs = library.Tracks.ToDictionary(track => track.Id, track => track.Song);
        return [.. library.Playlists.Select(playlist => new ImportedPlaylist(
            playlist.Name,
            [.. playlist.TrackIds.Select(id => songs[id])]))];
    }

    /// <summary>
    /// The songs of the export with their ratings, plays and dates added, and its own playlists with the ids of their
    /// songs; <c>null</c> if it is no valid property list. A song without title is left out, also from the
    /// playlists; a playlist without songs is left out.
    /// </summary>
    public static AppleMusicLibrary? ParseLibrary(string text)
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

    private static AppleMusicLibrary? ParseInternal(string text)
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

        Dictionary<long, AppleMusicTrack> tracks = [];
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
                        && TrackOf(trackId, trackProperties) is { } song)
                    {
                        tracks[trackId] = song;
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

        List<AppleMusicPlaylist> result = [];
        foreach (Dictionary<string, object?> playlist in playlists.Where(IsOwnPlaylist))
        {
            string? name = ImportTexts.Clean(playlist.GetValueOrDefault("Name") as string);
            if (name is null || playlist.GetValueOrDefault("Playlist Items") is not List<object?> entries)
            {
                continue;
            }

            List<long> trackIds = [.. entries
                .OfType<Dictionary<string, object?>>()
                .Select(entry => entry.GetValueOrDefault("Track ID"))
                .OfType<long>()
                .Where(tracks.ContainsKey)];
            if (trackIds.Count > 0)
            {
                result.Add(new AppleMusicPlaylist(name, trackIds));
            }
        }

        return new AppleMusicLibrary([.. tracks.Values], result);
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

    private static AppleMusicTrack? TrackOf(long id, Dictionary<string, object?> track)
    {
        if (ImportTexts.Clean(track.GetValueOrDefault("Name") as string) is not { } title)
        {
            return null;
        }

        string? artist = ImportTexts.Clean(track.GetValueOrDefault("Artist") as string);
        TimeSpan? duration = track.GetValueOrDefault("Total Time") is long milliseconds && milliseconds > 0
            ? TimeSpan.FromMilliseconds(milliseconds)
            : null;
        ImportedSong song = new(
            title,
            artist is null ? [] : [artist],
            ImportTexts.Clean(track.GetValueOrDefault("Album") as string),
            duration,
            track.GetValueOrDefault("Location") as string);
        int plays = track.GetValueOrDefault("Play Count") is long count && count > 0
            ? (int)Math.Min(count, int.MaxValue)
            : 0;
        return new AppleMusicTrack(
            id,
            song,
            !_notMusicKeys.Any(key => IsTrue(track, key)),
            RatingOf(track),
            plays,
            DateOf(track.GetValueOrDefault("Play Date UTC")),
            DateOf(track.GetValueOrDefault("Date Added")));
    }

    /// <summary>
    /// The rating in stars from 1 to 5: the app stores 0 to 100, 20 per star. A rating the app computed from the
    /// rating of the album ("Rating Computed") is no rating of the song and is left out.
    /// </summary>
    private static int? RatingOf(Dictionary<string, object?> track)
    {
        if (IsTrue(track, "Rating Computed") || track.GetValueOrDefault("Rating") is not long rating || rating <= 0)
        {
            return null;
        }

        return (int)Math.Clamp((Math.Min(rating, 100) + 10) / 20, 1, 5);
    }

    /// <summary>
    /// A date of the property list (ISO 8601 in UTC, e.g. <c>2019-03-04T18:20:00Z</c>); <c>null</c> without one.
    /// </summary>
    private static DateTimeOffset? DateOf(object? value)
    {
        return value is string text && DateTimeOffset.TryParse(
            text,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out DateTimeOffset date)
            ? date
            : null;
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
