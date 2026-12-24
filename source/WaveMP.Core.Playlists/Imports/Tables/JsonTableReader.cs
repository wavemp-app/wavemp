using System.Text.Json;

namespace WaveMP.Core.Playlists.Imports.Tables;

/// <summary>
/// Reads a JSON file as a table: the records are the objects of the array that holds the most of them times the values
/// they have, wherever it is (<c>[...]</c>, <c>{"tracks": [...]}</c> or
/// <c>{"playlists": [{"items": [...]}]}</c>). Every value of a record is a column named by its path, e.g.
/// <c>track.album.name</c>; an array gives several values (<c>track.artists[].name</c>).
/// The values of the objects around the records are columns as well, one <c>../</c> per level, e.g. <c>../name</c>
/// for the name of the playlist of its songs.
/// </summary>
internal static class JsonTableReader
{
    /// <summary>
    /// Deepest nesting of objects within a record that is read.
    /// </summary>
    private const int MaxDepth = 8;

    /// <summary>
    /// Most columns of a table; the paths after them are left out.
    /// </summary>
    public const int MaxColumns = 200;

    /// <summary>
    /// How many objects of an array show which values its objects have.
    /// </summary>
    private const int SampledObjects = 50;

    /// <summary>
    /// The table of the JSON; <c>null</c> if it has no array of objects.
    /// </summary>
    public static PlaylistTable? Read(JsonElement root)
    {
        // The records are the objects that are many and rich in values of their own: an array of artists within each
        // song has more objects than the songs, but far fewer values per object; the playlists around the songs have
        // fewer objects, and their songs do not count as their values.
        Dictionary<string, (int Objects, HashSet<string> Paths)> candidates = new(StringComparer.Ordinal);
        Walk(root, (path, array, _) =>
        {
            if (!candidates.TryGetValue(path, out (int Objects, HashSet<string> Paths) candidate))
            {
                candidate = (0, new HashSet<string>(StringComparer.Ordinal));
            }

            foreach (JsonElement item in array.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.Object))
            {
                if (candidate.Objects++ < SampledObjects)
                {
                    HashSet<string> paths = candidate.Paths;
                    Flatten(item, string.Empty, 0, false, (key, _) => paths.Add(key));
                }
            }

            candidates[path] = candidate;
            return true;
        });
        if (candidates.Where(pair => pair.Value.Objects > 0 && pair.Value.Paths.Count > 0)
                .OrderByDescending(pair => (long)pair.Value.Objects * pair.Value.Paths.Count)
                .ThenBy(pair => pair.Key.Split("[]").Length)
                .ThenBy(pair => pair.Key.Length)
                .Select(pair => pair.Key)
                .FirstOrDefault() is not { } recordPath)
        {
            return null;
        }

        List<string> keys = [];
        Dictionary<string, int> indexes = new(StringComparer.Ordinal);
        List<Dictionary<int, List<string>>> records = [];
        Walk(root, (path, array, outer) =>
        {
            if (path != recordPath)
            {
                return recordPath.StartsWith(path, StringComparison.Ordinal);
            }

            foreach (JsonElement item in array.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.Object))
            {
                Dictionary<int, List<string>> values = [];
                Flatten(item, string.Empty, 0, true, (key, value) => Add(values, key, value));
                for (int level = 0; level < outer.Count; level++)
                {
                    string prefix = string.Concat(Enumerable.Repeat("../", level + 1));
                    Flatten(outer[outer.Count - 1 - level], prefix, 0, false, (key, value) => Add(values, key, value));
                }

                records.Add(values);
            }

            return false;
        });

        List<IReadOnlyList<IReadOnlyList<string>>> rows = [.. records.Select(values =>
            (IReadOnlyList<IReadOnlyList<string>>)[.. Enumerable.Range(0, keys.Count).Select(index =>
                values.TryGetValue(index, out List<string>? cell) ? (IReadOnlyList<string>)cell : [])])];
        List<TableColumn> columns = [.. keys.Select((key, index) =>
            new TableColumn(key, key, PlaylistTable.SamplesOf(rows, index)))];
        return new PlaylistTable(PlaylistFileFormat.Json, null, true, columns, rows);

        void Add(Dictionary<int, List<string>> values, string key, string value)
        {
            if (!indexes.TryGetValue(key, out int index))
            {
                if (keys.Count >= MaxColumns)
                {
                    return;
                }

                index = keys.Count;
                indexes[key] = index;
                keys.Add(key);
            }

            if (!values.TryGetValue(index, out List<string>? cell))
            {
                values[index] = cell = [];
            }

            cell.Add(value);
        }
    }

    /// <summary>
    /// Calls <paramref name="visit"/> for every array of the JSON with its path (e.g. <c>playlists[].items[]</c>) and
    /// the objects around it (the elements of the arrays on the way, the root object first); goes into the objects of
    /// the array if it returns <c>true</c>.
    /// </summary>
    private static void Walk(JsonElement root, Func<string, JsonElement, IReadOnlyList<JsonElement>, bool> visit)
    {
        List<JsonElement> outer = [];
        if (root.ValueKind == JsonValueKind.Array)
        {
            VisitArray("[]", root);
        }
        else if (root.ValueKind == JsonValueKind.Object)
        {
            outer.Add(root);
            VisitObject(root, string.Empty, 0);
        }

        void VisitObject(JsonElement element, string path, int depth)
        {
            if (depth > MaxDepth)
            {
                return;
            }

            foreach (JsonProperty property in element.EnumerateObject())
            {
                string child = path.Length == 0 ? property.Name : path + "." + property.Name;
                if (property.Value.ValueKind == JsonValueKind.Array)
                {
                    VisitArray(child + "[]", property.Value);
                }
                else if (property.Value.ValueKind == JsonValueKind.Object)
                {
                    VisitObject(property.Value, child, depth + 1);
                }
            }
        }

        void VisitArray(string path, JsonElement array)
        {
            if (!visit(path, array, outer))
            {
                return;
            }

            foreach (JsonElement item in array.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.Object))
            {
                outer.Add(item);
                VisitObject(item, path, 0);
                outer.RemoveAt(outer.Count - 1);
            }
        }
    }

    /// <summary>
    /// The values of an object by their paths below <paramref name="prefix"/>; arrays of objects only within a record.
    /// </summary>
    private static void Flatten(
        JsonElement element,
        string prefix,
        int depth,
        bool record,
        Action<string, string> add)
    {
        if (depth > MaxDepth)
        {
            return;
        }

        foreach (JsonProperty property in element.EnumerateObject())
        {
            string key = prefix + property.Name;
            JsonElement value = property.Value;
            switch (value.ValueKind)
            {
                case JsonValueKind.Object:
                    Flatten(value, key + ".", depth + 1, record, add);
                    break;
                case JsonValueKind.Array:
                    foreach (JsonElement item in value.EnumerateArray())
                    {
                        if (item.ValueKind == JsonValueKind.Object && record)
                        {
                            Flatten(item, key + "[].", depth + 1, record, add);
                        }
                        else if (Scalar(item) is { } text)
                        {
                            add(key + "[]", text);
                        }
                    }

                    break;
                default:
                    if (Scalar(value) is { } scalar)
                    {
                        add(key, scalar);
                    }

                    break;
            }
        }
    }

    private static string? Scalar(JsonElement value)
    {
        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.GetRawText(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            _ => null,
        };
    }
}
