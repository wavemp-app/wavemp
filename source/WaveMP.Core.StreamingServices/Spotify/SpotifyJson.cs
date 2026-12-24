using System.Globalization;
using System.Text.Json;
using WaveMP.Core.StreamingServices.Spotify.Models;

namespace WaveMP.Core.StreamingServices.Spotify;

/// <summary>
/// Reads the objects of the Spotify Web API. Tolerant: a missing or unexpected value leaves its field empty instead of
/// failing the whole answer, and both the current names (playlists with <c>items</c>, entries with <c>item</c>) and the
/// earlier ones (<c>tracks</c>, <c>track</c>) are understood. Only HTTPS addresses are taken over.
/// </summary>
internal static class SpotifyJson
{
    /// <summary>
    /// Width of a list row's artwork that a thumbnail should still fill.
    /// </summary>
    private const int ThumbnailWidth = 120;

    public static SpotifyAccount? ReadAccount(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        string? name = Text(root, "display_name") ?? Text(root, "id");
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        bool premium = string.Equals(Text(root, "product"), "premium", StringComparison.OrdinalIgnoreCase);
        return new SpotifyAccount(name, premium, Text(root, "id"));
    }

    public static SpotifyPlayer ReadPlayer(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            return SpotifyPlayer.Inactive;
        }

        SpotifyDevice? device = root.TryGetProperty("device", out JsonElement deviceElement)
            ? ReadDevice(deviceElement)
            : null;
        SpotifyTrack? track = root.TryGetProperty("item", out JsonElement item) ? ReadTrack(item) : null;
        string? context = root.TryGetProperty("context", out JsonElement contextElement)
            ? Text(contextElement, "uri")
            : null;
        return new SpotifyPlayer(
            IsActive: device is not null || track is not null,
            IsPlaying: Boolean(root, "is_playing"),
            Progress: TimeSpan.FromMilliseconds(Math.Max(0, Integer(root, "progress_ms") ?? 0)),
            Track: track,
            Device: device,
            ContextUri: context);
    }

    public static IReadOnlyList<SpotifyDevice> ReadDevices(JsonElement root)
    {
        return root.ValueKind == JsonValueKind.Object
            && root.TryGetProperty("devices", out JsonElement devices)
            && devices.ValueKind == JsonValueKind.Array
            ? [.. devices.EnumerateArray().Select(ReadDevice).OfType<SpotifyDevice>()]
            : [];
    }

    public static SpotifyDevice? ReadDevice(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object || Text(element, "name") is not { } name)
        {
            return null;
        }

        return new SpotifyDevice(
            Text(element, "id"),
            name,
            Text(element, "type") ?? "Unknown",
            Boolean(element, "is_active"),
            Boolean(element, "is_restricted"),
            Integer(element, "volume_percent") is { } volume ? Math.Clamp(volume, 0, 100) : null,
            Boolean(element, "supports_volume"));
    }

    /// <summary>
    /// A song or an episode; <c>null</c> for anything else (e.g. an entry that was removed at Spotify).
    /// </summary>
    public static SpotifyTrack? ReadTrack(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object
            || Text(element, "id") is not { } id
            || Text(element, "uri") is not { } uri
            || Text(element, "name") is not { } name)
        {
            return null;
        }

        List<string> artists = Names(element, "artists");
        string? albumName = null;
        SpotifyImage? image = null;
        if (element.TryGetProperty("album", out JsonElement album) && album.ValueKind == JsonValueKind.Object)
        {
            albumName = Text(album, "name");
            image = ReadImage(album);
        }
        else if (element.TryGetProperty("show", out JsonElement show) && show.ValueKind == JsonValueKind.Object)
        {
            // An episode: the show is its artist and album.
            if (Text(show, "name") is { } showName)
            {
                artists = [showName];
                albumName = showName;
            }

            image = ReadImage(element) ?? ReadImage(show);
        }

        bool playable = !element.TryGetProperty("is_playable", out JsonElement isPlayable)
            || isPlayable.ValueKind != JsonValueKind.False;
        return new SpotifyTrack(
            id,
            uri,
            name,
            artists,
            albumName,
            TimeSpan.FromMilliseconds(Math.Max(0, Integer(element, "duration_ms") ?? 0)),
            image,
            playable,
            ExternalUrl(element),
            element.TryGetProperty("external_ids", out JsonElement ids) ? Text(ids, "isrc") : null);
    }

    /// <summary>
    /// The song of an entry of a playlist for an import: a song of Spotify or a local file the account added to the
    /// playlist (which has no Spotify ID; its URI stands in for it). <c>null</c> for an episode or anything else.
    /// </summary>
    public static SpotifyTrack? ReadImportEntry(JsonElement entry)
    {
        if (entry.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        foreach (string member in (string[])["item", "track"])
        {
            if (!entry.TryGetProperty(member, out JsonElement track) || track.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            if (Text(track, "type") is { } type && type != "track")
            {
                return null;
            }

            bool local = (track.TryGetProperty("is_local", out JsonElement isLocal)
                    && isLocal.ValueKind == JsonValueKind.True)
                || (entry.TryGetProperty("is_local", out JsonElement entryLocal)
                    && entryLocal.ValueKind == JsonValueKind.True);
            if (local && Text(track, "id") is null && Text(track, "uri") is { } uri && Text(track, "name") is { } name)
            {
                string? album = track.TryGetProperty("album", out JsonElement albumElement)
                    ? Text(albumElement, "name")
                    : null;
                return new SpotifyTrack(
                    uri,
                    uri,
                    name,
                    Names(track, "artists"),
                    album,
                    TimeSpan.FromMilliseconds(Math.Max(0, Integer(track, "duration_ms") ?? 0)),
                    null,
                    false,
                    null);
            }

            return ReadTrack(track);
        }

        return null;
    }

    public static SpotifyPlaylist? ReadPlaylist(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object
            || Text(element, "id") is not { } id
            || Text(element, "uri") is not { } uri)
        {
            return null;
        }

        string? owner = element.TryGetProperty("owner", out JsonElement ownerElement)
            ? Text(ownerElement, "display_name") ?? Text(ownerElement, "id")
            : null;
        int count = 0;
        foreach (string member in (string[])["items", "tracks"])
        {
            if (element.TryGetProperty(member, out JsonElement contents) && Integer(contents, "total") is { } total)
            {
                count = total;
                break;
            }
        }

        return new SpotifyPlaylist(
            id,
            uri,
            Text(element, "name") ?? string.Empty,
            owner,
            Math.Max(0, count),
            ReadImage(element),
            ExternalUrl(element),
            element.TryGetProperty("owner", out JsonElement ownerOf) ? Text(ownerOf, "id") : null,
            Boolean(element, "collaborative"));
    }

    public static SpotifyAlbum? ReadAlbum(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object
            || Text(element, "id") is not { } id
            || Text(element, "uri") is not { } uri)
        {
            return null;
        }

        string? released = Text(element, "release_date");
        int? year = released is { Length: >= 4 }
            && int.TryParse(released[..4], NumberStyles.None, CultureInfo.InvariantCulture, out int parsed)
            ? parsed
            : null;
        return new SpotifyAlbum(
            id,
            uri,
            Text(element, "name") ?? string.Empty,
            Names(element, "artists"),
            Math.Max(0, Integer(element, "total_tracks") ?? 0),
            year,
            ReadImage(element),
            ExternalUrl(element));
    }

    /// <summary>
    /// A page of Spotify (<c>items</c>, <c>offset</c>, <c>limit</c>, <c>total</c>); items that cannot be read are
    /// left out.
    /// </summary>
    public static SpotifyPage<T> ReadPage<T>(JsonElement root, Func<JsonElement, T?> read)
        where T : class
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            return new SpotifyPage<T>([], 0, 0, 0);
        }

        List<T> items = [];
        if (root.TryGetProperty("items", out JsonElement elements) && elements.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement element in elements.EnumerateArray())
            {
                if (read(element) is { } item)
                {
                    items.Add(item);
                }
            }
        }

        return new SpotifyPage<T>(
            items,
            Math.Max(0, Integer(root, "offset") ?? 0),
            Math.Max(0, Integer(root, "limit") ?? items.Count),
            Math.Max(items.Count, Integer(root, "total") ?? items.Count));
    }

    /// <summary>
    /// The song of an entry of a playlist (<c>item</c>, earlier <c>track</c>) or of the saved songs (<c>track</c>).
    /// </summary>
    public static SpotifyTrack? ReadEntry(JsonElement entry)
    {
        if (entry.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        foreach (string member in (string[])["item", "track"])
        {
            if (entry.TryGetProperty(member, out JsonElement track) && track.ValueKind == JsonValueKind.Object)
            {
                return ReadTrack(track);
            }
        }

        return null;
    }

    /// <summary>
    /// The album of an entry of the saved albums.
    /// </summary>
    public static SpotifyAlbum? ReadSavedAlbum(JsonElement entry)
    {
        return entry.ValueKind == JsonValueKind.Object && entry.TryGetProperty("album", out JsonElement album)
            ? ReadAlbum(album)
            : null;
    }

    /// <summary>
    /// The pictures of an object (<c>images</c>): the largest for the player and the smallest one that still fills a
    /// list row. Spotify sorts them from the largest, but the widths decide.
    /// </summary>
    public static SpotifyImage? ReadImage(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object
            || !element.TryGetProperty("images", out JsonElement images)
            || images.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        List<(string Url, int Width)> pictures = [];
        foreach (JsonElement image in images.EnumerateArray())
        {
            if (Text(image, "url") is { } url && IsHttps(url))
            {
                pictures.Add((url, Integer(image, "width") ?? 0));
            }
        }

        if (pictures.Count == 0)
        {
            return null;
        }

        string largest = pictures.MaxBy(picture => picture.Width).Url;
        string thumbnail = pictures
            .Where(picture => picture.Width >= ThumbnailWidth)
            .OrderBy(picture => picture.Width)
            .Select(picture => picture.Url)
            .FirstOrDefault() ?? largest;
        return new SpotifyImage(largest, thumbnail);
    }

    /// <summary>
    /// The reason in an error answer of Spotify (<c>error.reason</c>), e.g. <c>NO_ACTIVE_DEVICE</c>.
    /// </summary>
    public static string? ReadErrorReason(JsonElement root)
    {
        return root.ValueKind == JsonValueKind.Object
            && root.TryGetProperty("error", out JsonElement error)
            && error.ValueKind == JsonValueKind.Object
            ? Text(error, "reason")
            : null;
    }

    private static string? ExternalUrl(JsonElement element)
    {
        return element.TryGetProperty("external_urls", out JsonElement urls)
            && Text(urls, "spotify") is { } url
            && IsHttps(url)
            ? url
            : null;
    }

    private static List<string> Names(JsonElement element, string member)
    {
        return element.TryGetProperty(member, out JsonElement list) && list.ValueKind == JsonValueKind.Array
            ? [.. list.EnumerateArray().Select(entry => Text(entry, "name")).OfType<string>()]
            : [];
    }

    private static bool IsHttps(string url)
    {
        return Uri.TryCreate(url, UriKind.Absolute, out Uri? parsed) && parsed.Scheme == Uri.UriSchemeHttps;
    }

    private static string? Text(JsonElement element, string member)
    {
        return element.ValueKind == JsonValueKind.Object
            && element.TryGetProperty(member, out JsonElement value)
            && value.ValueKind == JsonValueKind.String
            && value.GetString() is { Length: > 0 } text
            ? text
            : null;
    }

    private static int? Integer(JsonElement element, string member)
    {
        return element.ValueKind == JsonValueKind.Object
            && element.TryGetProperty(member, out JsonElement value)
            && value.ValueKind == JsonValueKind.Number
            && value.TryGetInt64(out long number)
            ? (int)Math.Clamp(number, int.MinValue, int.MaxValue)
            : null;
    }

    private static bool Boolean(JsonElement element, string member)
    {
        return element.ValueKind == JsonValueKind.Object
            && element.TryGetProperty(member, out JsonElement value)
            && value.ValueKind == JsonValueKind.True;
    }
}
