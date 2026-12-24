using System.Xml.Linq;

namespace WaveMP.Core.Playlists.Imports.Formats;

/// <summary>
/// Reads XSPF playlists (<c>&lt;playlist version="1" xmlns="http://xspf.org/ns/0/"&gt;</c>, see
/// https://xspf.org/spec): the <c>title</c> of the playlist and in <c>trackList</c> every <c>track</c> with
/// <c>location</c> (the first of them), <c>title</c>, <c>creator</c> (the artist), <c>album</c> and
/// <c>duration</c> (milliseconds).
/// </summary>
internal static class XspfPlaylistParser
{
    public const string Namespace = "http://xspf.org/ns/0/";

    public static bool Recognizes(XDocument document)
    {
        return document.Root is { } root
            && ImportXml.IsNamed(root, "playlist")
            && (root.Name.NamespaceName == Namespace || ImportXml.Child(root, "trackList") is not null);
    }

    public static ImportedPlaylist Parse(XDocument document, string defaultName)
    {
        XElement root = document.Root!;
        IEnumerable<ImportedSong?> songs = (ImportXml.Child(root, "trackList")?.Elements() ?? [])
            .Where(track => ImportXml.IsNamed(track, "track"))
            .Select(track => ImportedSongs.Of(
                ImportXml.ChildText(track, "title"),
                ImportXml.ChildText(track, "creator"),
                ImportXml.ChildText(track, "album"),
                ImportedSongs.Milliseconds(ImportXml.ChildText(track, "duration")),
                ImportXml.ChildText(track, "location")));
        return ImportedSongs.Playlist(ImportXml.ChildText(root, "title"), defaultName, songs);
    }
}
