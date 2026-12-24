using System.Xml.Linq;

namespace WaveMP.Core.Playlists.Imports.Formats;

/// <summary>
/// Reads the playlists of Windows Media Player (WPL, <c>&lt;?wpl version="1.0"?&gt;</c>) and of Zune (ZPL,
/// <c>&lt;?zpl version="2.0"?&gt;</c>): a SMIL document whose <c>head/title</c> names the playlist and whose
/// <c>media</c> elements name the songs by <c>src</c>, the path of the file. Newer versions add the attributes
/// <c>trackTitle</c>, <c>trackArtist</c>, <c>albumTitle</c>, <c>albumArtist</c> and <c>duration</c> (milliseconds);
/// without them artist and title come from the file name.
/// </summary>
internal static class WplPlaylistParser
{
    public static bool Recognizes(XDocument document)
    {
        return document.Root is { } root && ImportXml.IsNamed(root, "smil");
    }

    /// <summary>
    /// Whether the document is a playlist of Zune: its processing instruction or, without one, the extension of the
    /// file.
    /// </summary>
    public static bool IsZune(XDocument document, string? fileName)
    {
        string? target = ImportXml.ProcessingInstruction(document);
        if (target is not null && (target.Equals("zpl", StringComparison.OrdinalIgnoreCase)
            || target.Equals("wpl", StringComparison.OrdinalIgnoreCase)))
        {
            return target.Equals("zpl", StringComparison.OrdinalIgnoreCase);
        }

        return fileName?.EndsWith(".zpl", StringComparison.OrdinalIgnoreCase) == true;
    }

    public static ImportedPlaylist Parse(XDocument document, string defaultName)
    {
        XElement root = document.Root!;
        string? name = ImportXml.Child(root, "head") is { } head ? ImportXml.ChildText(head, "title") : null;
        IEnumerable<ImportedSong?> songs = root.Descendants()
            .Where(element => ImportXml.IsNamed(element, "media"))
            .Select(media => ImportedSongs.Of(
                ImportXml.Attribute(media, "trackTitle"),
                ImportXml.Attribute(media, "trackArtist") ?? ImportXml.Attribute(media, "albumArtist"),
                ImportXml.Attribute(media, "albumTitle"),
                ImportedSongs.Milliseconds(ImportXml.Attribute(media, "duration")),
                ImportXml.Attribute(media, "src")));
        return ImportedSongs.Playlist(name, defaultName, songs);
    }
}
