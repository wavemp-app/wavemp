using WaveMP.Data.Texts;

namespace WaveMP.Core.Playlists.Imports.Tables;

/// <summary>
/// Reads the songs of a table with a mapping of its columns to the fields of WaveMP. A column the mapping does not
/// name, or a key the table does not have, is ignored. Several columns may fill the artists; of the other fields the
/// first column counts. A row without title is left out; a row without artist takes its album artist.
/// </summary>
internal static class PlaylistTableMapper
{
    public static MappedTable Map(PlaylistTable table, IReadOnlyList<ColumnMapping> mapping, string defaultName)
    {
        Dictionary<string, PlaylistField> byKey = new(StringComparer.Ordinal);
        foreach (ColumnMapping column in mapping)
        {
            byKey.TryAdd(column.Column, column.Field);
        }

        List<ColumnMapping> applied = [.. table.Columns.Select(column =>
            new ColumnMapping(column.Key, byKey.GetValueOrDefault(column.Key, PlaylistField.Ignore)))];
        List<MappingProblem> problems = [];
        Dictionary<PlaylistField, int> first = [];
        List<int> artistColumns = [];
        for (int index = 0; index < applied.Count; index++)
        {
            PlaylistField field = applied[index].Field;
            if (field == PlaylistField.Artists)
            {
                artistColumns.Add(index);
            }
            else if (field != PlaylistField.Ignore && !first.TryAdd(field, index)
                && !problems.Any(problem => problem.Field == field))
            {
                problems.Add(new MappingProblem(MappingProblemCode.DuplicateField, field));
            }
        }

        if (!first.ContainsKey(PlaylistField.Title))
        {
            problems.Insert(0, new MappingProblem(MappingProblemCode.TitleRequired));
            return new MappedTable(applied, [], [], problems);
        }

        bool milliseconds = first.TryGetValue(PlaylistField.Duration, out int durationColumn)
            && InMilliseconds(table.Columns[durationColumn]);
        List<MappedSong> songs = [];
        foreach (IReadOnlyList<IReadOnlyList<string>> row in table.Rows)
        {
            if (ImportTexts.Clean(Text(row, PlaylistField.Title, " ")) is not { } title)
            {
                continue;
            }

            string? albumArtist = ImportTexts.Clean(Text(row, PlaylistField.AlbumArtist, ", "));
            IReadOnlyList<string> artists = TableValues.Artists(artistColumns.SelectMany(index => row[index]));
            ImportedSong song = new(
                title,
                artists.Count == 0 && albumArtist is not null ? [albumArtist] : artists,
                ImportTexts.Clean(Value(row, PlaylistField.Album)),
                TableValues.Duration(Value(row, PlaylistField.Duration), milliseconds),
                ImportTexts.Clean(Value(row, PlaylistField.Path)));
            songs.Add(new MappedSong(
                song,
                ImportTexts.Clean(Value(row, PlaylistField.Playlist)) ?? defaultName,
                albumArtist,
                TableValues.Number(Value(row, PlaylistField.TrackNumber)),
                TableValues.Year(Value(row, PlaylistField.Year)),
                ImportTexts.Clean(Value(row, PlaylistField.Isrc)),
                TableValues.Number(Value(row, PlaylistField.Position))));
        }

        if (songs.Count == 0)
        {
            problems.Add(new MappingProblem(MappingProblemCode.NoSongs));
        }

        return new MappedTable(applied, songs, PlaylistsOf(songs), problems);

        string? Value(IReadOnlyList<IReadOnlyList<string>> row, PlaylistField field)
        {
            return first.TryGetValue(field, out int index) && index < row.Count ? row[index].FirstOrDefault() : null;
        }

        string? Text(IReadOnlyList<IReadOnlyList<string>> row, PlaylistField field, string separator)
        {
            return first.TryGetValue(field, out int index) && index < row.Count && row[index].Count > 0
                ? string.Join(separator, row[index])
                : null;
        }
    }

    /// <summary>
    /// Whether a duration column counts in milliseconds: its name or path ends with "ms".
    /// </summary>
    private static bool InMilliseconds(TableColumn column)
    {
        string? key = NameKeys.Of(column.Name ?? string.Empty);
        return key is not null && key.EndsWith("ms", StringComparison.Ordinal);
    }

    private static List<ImportedPlaylist> PlaylistsOf(List<MappedSong> songs)
    {
        return [.. songs
            .Select((song, index) => (Song: song, Index: index))
            .GroupBy(item => item.Song.Playlist, StringComparer.Ordinal)
            .Select(group => new ImportedPlaylist(
                group.Key,
                [.. group
                    .OrderBy(item => item.Song.Position ?? int.MaxValue)
                    .ThenBy(item => item.Index)
                    .Select(item => item.Song.Song)]))];
    }
}
