using WaveMP.Data.Texts;

namespace WaveMP.Core.Playlists.Imports.Tables;

/// <summary>
/// Proposes a mapping for a table no preset knows: a column whose name (without regard to case, spaces and
/// punctuation) is a usual name of a field fills it, e.g. "Track Name", "Title" or "Song" the title, "Artist Name(s)"
/// or "Artist" the artists, "Track Duration (ms)", "Duration" or "Time" the duration. A path of a JSON file counts by
/// its longest end that is such a name, so <c>track.album.name</c> is the album and <c>track.name</c> the title; the
/// name or title of the object around the records (<c>../name</c>) is the playlist. Each
/// field takes the column that agrees best, the first of them if several agree as well.
/// </summary>
internal static class ColumnGuesser
{
    private static readonly (PlaylistField Field, string[] Names)[] _names =
    [
        (PlaylistField.Title, ["trackname", "title", "songname", "song", "tracktitle", "songtitle", "name", "track",
            "titel"]),
        (PlaylistField.Artists, ["artistnames", "artistname", "artist", "artists", "artistsname", "trackartist",
            "trackartists", "performer", "creator", "interpret", "kunstler", "kunstlername", "kunstlernamen"]),
        (PlaylistField.Album, ["albumname", "album", "albumtitle", "release", "albumtitel"]),
        (PlaylistField.AlbumArtist, ["albumartistnames", "albumartistname", "albumartist", "albumartists",
            "albumartistsname", "albuminterpret", "albumkunstler"]),
        (PlaylistField.Duration, ["trackdurationms", "durationms", "duration", "length", "time", "tracklength",
            "tracktime", "dauer", "lange"]),
        (PlaylistField.TrackNumber, ["tracknumber", "trackno", "tracknr", "tracknum", "titelnummer"]),
        (PlaylistField.Year, ["year", "releaseyear", "albumreleasedate", "releasedate", "jahr"]),
        (PlaylistField.Isrc, ["isrc"]),
        (PlaylistField.Path, ["path", "location", "file", "filepath", "filename", "pfad", "datei"]),
        (PlaylistField.Position, ["position", "pos", "playlistposition", "index"]),
        (PlaylistField.Playlist, ["playlistname", "playlist", "playlisttitle"]),
    ];

    private static readonly Dictionary<string, PlaylistField> _fieldsByName = _names
        .SelectMany(entry => entry.Names.Select(name => (name, entry.Field)))
        .ToDictionary(pair => pair.name, pair => pair.Field, StringComparer.Ordinal);

    /// <summary>
    /// Whether a name of a column is a usual name of a field.
    /// </summary>
    public static bool IsKnownName(string name)
    {
        return NameKeys.Of(name) is { } key && _fieldsByName.ContainsKey(key);
    }

    /// <summary>
    /// The proposed mapping: every column with its field, <see cref="PlaylistField.Ignore"/> for those that fill none.
    /// </summary>
    public static IReadOnlyList<ColumnMapping> Guess(PlaylistTable table)
    {
        List<(int Index, PlaylistField Field, int Length)> candidates = [];
        for (int index = 0; index < table.Columns.Count; index++)
        {
            if (FieldOf(table.Columns[index].Name) is { } match)
            {
                candidates.Add((index, match.Field, match.Length));
            }
        }

        var chosen = candidates
            .GroupBy(candidate => candidate.Field)
            .Select(group => group.OrderByDescending(candidate => candidate.Length)
                .ThenBy(candidate => candidate.Index)
                .First())
            .ToDictionary(candidate => candidate.Index, candidate => candidate.Field);
        return [.. table.Columns.Select((column, index) => new ColumnMapping(
            column.Key,
            chosen.GetValueOrDefault(index, PlaylistField.Ignore)))];
    }

    /// <summary>
    /// The field of a name or path and how many of its parts agree; <c>null</c> if none agrees.
    /// </summary>
    private static (PlaylistField Field, int Length)? FieldOf(string? name)
    {
        if (name is null)
        {
            return null;
        }

        // A field of the object around the records (e.g. the playlist of its songs) names their playlist.
        if (name.StartsWith("../", StringComparison.Ordinal))
        {
            string inner = name.Replace("../", string.Empty, StringComparison.Ordinal);
            (PlaylistField Field, int Length)? outer = FieldOf(inner);
            return outer is { Field: PlaylistField.Title or PlaylistField.Playlist } found
                ? (PlaylistField.Playlist, found.Length)
                : null;
        }

        string[] parts = [.. name
            .Split(['.', '/'], StringSplitOptions.RemoveEmptyEntries)
            .Select(part => part.Replace("[]", string.Empty, StringComparison.Ordinal))
            .Where(part => part.Length > 0)];
        for (int length = parts.Length; length >= 1; length--)
        {
            string? key = NameKeys.Of(string.Concat(parts[^length..]));
            if (key is not null && _fieldsByName.TryGetValue(key, out PlaylistField field))
            {
                return (field, length);
            }
        }

        return null;
    }
}
