using System.Xml.Linq;

namespace WaveMP.Core.Playlists.Imports.Formats;

/// <summary>
/// Reads B4S playlists of Winamp (<c>&lt;WinampXML&gt;&lt;playlist label="..."&gt;</c>): every <c>entry</c> names its
/// file in the attribute <c>Playstring</c> (<c>file:C:\...</c>), its display text "Artist - Title" in <c>Name</c> and
/// its duration in milliseconds in <c>Length</c>.
/// </summary>
internal static class B4sPlaylistParser
{
    public static bool Recognizes(XDocument document)
    {
        return document.Root is { } root && ImportXml.IsNamed(root, "WinampXML");
    }

    public static ImportedPlaylist Parse(XDocument document, string defaultName)
    {
        XElement? playlist = ImportXml.Child(document.Root!, "playlist");
        if (playlist is null)
        {
            return new ImportedPlaylist(defaultName, []);
        }

        IEnumerable<ImportedSong?> songs = ImportXml.Children(playlist, "entry").Select(entry => ImportedSongs.Of(
            ImportXml.ChildText(entry, "Name"),
            null,
            null,
            ImportedSongs.Milliseconds(ImportXml.ChildText(entry, "Length")),
            ImportXml.Attribute(entry, "Playstring"),
            true));
        return ImportedSongs.Playlist(ImportXml.Attribute(playlist, "label"), defaultName, songs);
    }
}
