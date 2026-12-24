using System.Text.Json;

namespace WaveMP.Core.Playlists.Imports.Formats;

/// <summary>
/// Reads JSPF playlists, the JSON form of XSPF (<c>{"playlist": {"title": ..., "track": [...]}}</c>, see
/// https://xspf.org/jspf): every track with <c>location</c> (an array or one text; the first counts),
/// <c>title</c>, <c>creator</c>, <c>album</c> and <c>duration</c> (milliseconds).
/// </summary>
internal static class JspfPlaylistParser
{
    /// <summary>
    /// Whether the JSON is a JSPF playlist: an object with an object <c>playlist</c> that has an array <c>track</c>.
    /// </summary>
    public static bool Recognizes(JsonElement root)
    {
        return root.ValueKind == JsonValueKind.Object
            && root.TryGetProperty("playlist", out JsonElement playlist)
            && playlist.ValueKind == JsonValueKind.Object
            && playlist.TryGetProperty("track", out JsonElement tracks)
            && tracks.ValueKind == JsonValueKind.Array;
    }

    public static ImportedPlaylist Parse(JsonElement root, string defaultName)
    {
        JsonElement playlist = root.GetProperty("playlist");
        IEnumerable<ImportedSong?> songs = playlist.GetProperty("track").EnumerateArray()
            .Where(track => track.ValueKind == JsonValueKind.Object)
            .Select(track => ImportedSongs.Of(
                Text(track, "title"),
                Text(track, "creator"),
                Text(track, "album"),
                ImportedSongs.Milliseconds(Text(track, "duration")),
                Text(track, "location")));
        return ImportedSongs.Playlist(Text(playlist, "title"), defaultName, songs);
    }

    /// <summary>
    /// A text or number of the object, or the first of an array of them; <c>null</c> without one.
    /// </summary>
    private static string? Text(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out JsonElement value))
        {
            return null;
        }

        if (value.ValueKind == JsonValueKind.Array)
        {
            value = value.EnumerateArray().FirstOrDefault();
        }

        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.GetRawText(),
            _ => null,
        };
    }
}
