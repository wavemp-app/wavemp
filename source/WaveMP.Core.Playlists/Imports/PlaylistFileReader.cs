using System.Text.Json;
using System.Xml.Linq;
using WaveMP.Core.Playlists.Imports.Formats;
using WaveMP.Core.Playlists.Imports.Presets;
using WaveMP.Core.Playlists.Imports.Tables;
using WaveMP.Core.Playlists.Names;

namespace WaveMP.Core.Playlists.Imports;

/// <summary>
/// Reads the playlists of an imported file by its content: an export of the Apple music app, WPL and ZPL, ASX, B4S,
/// XSPF, PLS, JSPF, M3U and M3U8 (see the parsers), or a table: JSON, TSV or CSV with any separator. A table is mapped
/// to the fields of WaveMP, with a mapping of the user or, without one, the preset that recognizes it or the usual
/// names of the columns (see <see cref="ColumnGuesser"/>). The name of a playlist that the file does not name is the
/// file name without its extension. Playlists without songs are left out; a file with more playlists or songs than
/// the limits allow is not read.
/// </summary>
public static class PlaylistFileReader
{
    /// <summary>
    /// Name of a playlist whose file names neither the playlist nor itself.
    /// </summary>
    public const string FallbackName = "Imported playlist";

    /// <summary>
    /// Reads the file and maps a table by the preset that recognizes it or by the names of its columns.
    /// </summary>
    public static PlaylistFileResult Read(
        ReadOnlySpan<byte> content,
        string? fileName,
        int maxPlaylists,
        int maxSongs)
    {
        PlaylistFileContent? file = Open(content, fileName, TableOptions.Detect);
        if (file is null)
        {
            return PlaylistFileResult.Of(PlaylistFileStatus.Unrecognized);
        }

        if (file.Table is not { } table)
        {
            return Limit(file.Format, file.Playlists ?? [], maxPlaylists, maxSongs);
        }

        MappedTable mapped = PlaylistTableMapper.Map(
            table,
            Propose(table, ShippedPresets.All).Mapping,
            file.DefaultName);
        return mapped.Problems.Any(problem => problem.Code == MappingProblemCode.TitleRequired)
            ? PlaylistFileResult.Of(PlaylistFileStatus.Unrecognized)
            : Limit(file.Format, mapped.Playlists, maxPlaylists, maxSongs);
    }

    /// <summary>
    /// What the file holds; <c>null</c> if it is none of the formats or damaged.
    /// </summary>
    /// <param name="content">The bytes of the file.</param>
    /// <param name="fileName">Its name: the name of a playlist it does not name, and a hint to the format.</param>
    /// <param name="options">How a delimited table is read.</param>
    public static PlaylistFileContent? Open(ReadOnlySpan<byte> content, string? fileName, TableOptions options)
    {
        string text = ImportTexts.Decode(content);
        string name = ImportTexts.FileNameOf(fileName) ?? FallbackName;
        if (AppleMusicLibraryParser.Recognizes(text))
        {
            return AppleMusicLibraryParser.Parse(text) is { } library
                ? new PlaylistFileContent(PlaylistFileFormat.AppleMusicLibrary, name, library, null)
                : null;
        }

        if (ImportXml.LooksLikeXml(text))
        {
            return ImportXml.Load(text) is { } document ? OpenXml(document, fileName, name) : null;
        }

        if (PlsPlaylistParser.Recognizes(text))
        {
            return Fixed(PlaylistFileFormat.Pls, name, PlsPlaylistParser.Parse(text, name));
        }

        string start = text.TrimStart(' ', '\t', '\r', '\n', '﻿');
        if (start.StartsWith('{') || start.StartsWith('['))
        {
            return OpenJson(text, name);
        }

        if (M3uPlaylistParser.Recognizes(text) || HasExtension(fileName, ".m3u", ".m3u8"))
        {
            return Fixed(PlaylistFileFormat.M3u, name, M3uPlaylistParser.Parse(text, name));
        }

        PlaylistTable? delimited = DelimitedTableReader.Read(text, options, HasExtension(fileName, ".tsv"));
        return delimited is null ? null : new PlaylistFileContent(delimited.Format, name, null, delimited);
    }

    /// <summary>
    /// The mapping proposed for a table: the preset that recognizes it best (see <see cref="PresetMatcher"/>), else
    /// the usual names of its columns.
    /// </summary>
    public static (PlaylistImportPreset? Preset, IReadOnlyList<ColumnMapping> Mapping) Propose(
        PlaylistTable table,
        IEnumerable<PlaylistImportPreset> presets)
    {
        PlaylistImportPreset? preset = PresetMatcher.Detect(table, presets).FirstOrDefault();
        return preset is null ? (null, ColumnGuesser.Guess(table)) : (preset, PresetMatcher.Apply(table, preset));
    }

    /// <summary>
    /// The playlists with songs under names a playlist may have, unless there are none or more than the limits allow.
    /// </summary>
    public static PlaylistFileResult Limit(
        PlaylistFileFormat format,
        IReadOnlyList<ImportedPlaylist> playlists,
        int maxPlaylists,
        int maxSongs)
    {
        List<ImportedPlaylist> withSongs = [.. playlists
            .Where(playlist => playlist.Songs.Count > 0)
            .Select(playlist => playlist with { Name = PlaylistNameOf(playlist.Name) })];
        if (withSongs.Count == 0)
        {
            return PlaylistFileResult.Of(PlaylistFileStatus.Empty);
        }

        if (withSongs.Count > maxPlaylists || withSongs.Sum(playlist => playlist.Songs.Count) > maxSongs)
        {
            return PlaylistFileResult.Of(PlaylistFileStatus.TooLarge);
        }

        return new PlaylistFileResult(PlaylistFileStatus.Ok, new PlaylistFile(format, withSongs));
    }

    /// <summary>
    /// The name as a playlist may have it: cut to <see cref="PlaylistNames.MaxLength"/> characters.
    /// </summary>
    internal static string PlaylistNameOf(string name)
    {
        if (name.Length <= PlaylistNames.MaxLength)
        {
            return name;
        }

        int length = char.IsHighSurrogate(name[PlaylistNames.MaxLength - 1])
            ? PlaylistNames.MaxLength - 1
            : PlaylistNames.MaxLength;
        return name[..length].TrimEnd();
    }

    private static PlaylistFileContent? OpenXml(XDocument document, string? fileName, string name)
    {
        if (WplPlaylistParser.Recognizes(document))
        {
            PlaylistFileFormat format = WplPlaylistParser.IsZune(document, fileName)
                ? PlaylistFileFormat.Zpl
                : PlaylistFileFormat.Wpl;
            return Fixed(format, name, WplPlaylistParser.Parse(document, name));
        }

        if (AsxPlaylistParser.Recognizes(document))
        {
            return Fixed(PlaylistFileFormat.Asx, name, AsxPlaylistParser.Parse(document, name));
        }

        if (B4sPlaylistParser.Recognizes(document))
        {
            return Fixed(PlaylistFileFormat.B4s, name, B4sPlaylistParser.Parse(document, name));
        }

        return XspfPlaylistParser.Recognizes(document)
            ? Fixed(PlaylistFileFormat.Xspf, name, XspfPlaylistParser.Parse(document, name))
            : null;
    }

    private static PlaylistFileContent? OpenJson(string text, string name)
    {
        try
        {
            using var document = JsonDocument.Parse(text, new JsonDocumentOptions
            {
                AllowTrailingCommas = true,
                CommentHandling = JsonCommentHandling.Skip,
            });
            if (JspfPlaylistParser.Recognizes(document.RootElement))
            {
                return Fixed(PlaylistFileFormat.Jspf, name, JspfPlaylistParser.Parse(document.RootElement, name));
            }

            PlaylistTable? table = JsonTableReader.Read(document.RootElement);
            return table is null ? null : new PlaylistFileContent(PlaylistFileFormat.Json, name, null, table);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static PlaylistFileContent Fixed(PlaylistFileFormat format, string name, ImportedPlaylist playlist)
    {
        return new PlaylistFileContent(format, name, [playlist], null);
    }

    private static bool HasExtension(string? fileName, params string[] extensions)
    {
        return fileName is not null
            && extensions.Any(extension => fileName.EndsWith(extension, StringComparison.OrdinalIgnoreCase));
    }
}
