using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using WaveMP.Core.Playlists.Imports.Tables;

namespace WaveMP.Core.Playlists.Imports.Presets;

/// <summary>
/// The presets that come with WaveMP: one data file per preset under <c>Imports/Presets/Files</c>, embedded in the
/// assembly; its id is the name of the file. A new preset needs no code, only its file:
/// <code>
/// {
///   "name": "Exportify (Spotify)",
///   "format": "Csv",
///   "sources": ["https://..."],
///   "columns": [{ "field": "Title", "names": ["Track Name"] }, { "field": "Ignore", "names": ["Track URI"] }]
/// }
/// </code>
/// <c>format</c> is <c>Csv</c> (also for TSV) or <c>Json</c>; <c>sources</c> names where the column layout was
/// checked against the documentation or an example export of the tool; every column of <c>columns</c> must be in a
/// table for the preset to recognize it.
/// </summary>
public static class ShippedPresets
{
    /// <summary>
    /// The start of the names of the embedded data files.
    /// </summary>
    public const string ResourcePrefix = "WaveMP.Core.Playlists.Presets.";

    private static readonly JsonSerializerOptions _options = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter<PlaylistField>(allowIntegerValues: false) },
    };

    private static readonly Lazy<IReadOnlyList<PlaylistImportPreset>> _all = new(Load);

    /// <summary>
    /// The shipped presets by name.
    /// </summary>
    public static IReadOnlyList<PlaylistImportPreset> All => _all.Value;

    /// <summary>
    /// Reads a data file of a preset.
    /// </summary>
    /// <exception cref="InvalidDataException">The file is no valid preset.</exception>
    internal static PlaylistImportPreset Parse(string id, string json)
    {
        PresetFile? file;
        try
        {
            file = JsonSerializer.Deserialize<PresetFile>(json, _options);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"The preset {id} is no valid JSON.", exception);
        }

        if (file is null
            || string.IsNullOrWhiteSpace(file.Name)
            || file.Format is not ("Csv" or "Json")
            || file.Sources is not { Count: > 0 }
            || file.Columns is not { Count: > 0 }
            || file.Columns.Any(column => column.Names is not { Count: > 0 }
                || column.Names.Any(string.IsNullOrWhiteSpace))
            || !file.Columns.Any(column => column.Field == PlaylistField.Title))
        {
            throw new InvalidDataException(
                $"The preset {id} needs a name, the format Csv or Json, sources and columns with names and a title.");
        }

        return new PlaylistImportPreset(
            id,
            file.Name.Trim(),
            PresetKind.Shipped,
            file.Format == "Json",
            null,
            null,
            [.. file.Columns.Select(column => new PresetColumn(column.Field, [.. column.Names!]))],
            [.. file.Sources]);
    }

    private static IReadOnlyList<PlaylistImportPreset> Load()
    {
        Assembly assembly = typeof(ShippedPresets).Assembly;
        List<PlaylistImportPreset> presets = [];
        foreach (string resource in assembly.GetManifestResourceNames()
                     .Where(name => name.StartsWith(ResourcePrefix, StringComparison.Ordinal)
                         && name.EndsWith(".json", StringComparison.Ordinal)))
        {
            using Stream stream = assembly.GetManifestResourceStream(resource)!;
            using StreamReader reader = new(stream);
            string id = resource[ResourcePrefix.Length..^".json".Length];
            presets.Add(Parse(id, reader.ReadToEnd()));
        }

        return [.. presets.OrderBy(preset => preset.Name, StringComparer.OrdinalIgnoreCase)];
    }

    private sealed class PresetFile
    {
        public string? Name { get; init; }

        public string? Format { get; init; }

        public List<string>? Sources { get; init; }

        public List<PresetFileColumn>? Columns { get; init; }
    }

    private sealed class PresetFileColumn
    {
        public PlaylistField Field { get; init; }

        public List<string>? Names { get; init; }
    }
}
