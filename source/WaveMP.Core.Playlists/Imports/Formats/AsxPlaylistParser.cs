using System.Xml.Linq;
using WaveMP.Core.Playlists.Imports.Tables;

namespace WaveMP.Core.Playlists.Imports.Formats;

/// <summary>
/// Reads ASX playlists of Windows Media Player (<c>&lt;asx version="3.0"&gt;</c>): the <c>title</c> of the root names
/// the playlist, every <c>entry</c> a song with <c>title</c>, <c>author</c> (the artist), <c>ref href</c> (the path or
/// address), <c>duration value</c> (<c>[hh:]mm:ss[.fff]</c>) and an album as <c>param name="Album"</c> or
/// <c>"WM/AlbumTitle"</c>. Element and attribute names are read without regard to case.
/// </summary>
internal static class AsxPlaylistParser
{
    private static readonly string[] _albumParameters = ["album", "albumtitle", "wm/albumtitle"];

    public static bool Recognizes(XDocument document)
    {
        return document.Root is { } root && ImportXml.IsNamed(root, "asx");
    }

    public static ImportedPlaylist Parse(XDocument document, string defaultName)
    {
        XElement root = document.Root!;
        IEnumerable<ImportedSong?> songs = ImportXml.Children(root, "entry").Select(entry =>
        {
            string? album = ImportXml.Children(entry, "param")
                .Where(param => ImportXml.Attribute(param, "name") is { } name
                    && _albumParameters.Contains(name.Trim().ToLowerInvariant()))
                .Select(param => ImportXml.Attribute(param, "value"))
                .FirstOrDefault();
            string? duration = ImportXml.Child(entry, "duration") is { } element
                ? ImportXml.Attribute(element, "value")
                : null;
            return ImportedSongs.Of(
                ImportXml.ChildText(entry, "title"),
                ImportXml.ChildText(entry, "author"),
                album,
                TableValues.Duration(duration, false),
                ImportXml.Child(entry, "ref") is { } reference ? ImportXml.Attribute(reference, "href") : null);
        });
        return ImportedSongs.Playlist(ImportXml.ChildText(root, "title"), defaultName, songs);
    }
}
