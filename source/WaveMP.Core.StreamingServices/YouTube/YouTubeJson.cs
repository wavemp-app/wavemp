using System.Text.Json;
using System.Xml;
using WaveMP.Core.StreamingServices.YouTube.Models;

namespace WaveMP.Core.StreamingServices.YouTube;

/// <summary>
/// Reads the resources of the YouTube Data API. Tolerant: a missing or unexpected value leaves its field empty instead
/// of failing the whole answer. Only HTTPS addresses are taken over.
/// </summary>
internal static class YouTubeJson
{
    /// <summary>
    /// The sizes of thumbnails YouTube names, smallest that still fills a list row first.
    /// </summary>
    private static readonly string[] _thumbnailSizes = ["medium", "default", "high", "standard", "maxres"];

    /// <summary>
    /// The channel of the account from <c>channels?mine=true</c>; an account without a channel has an empty name.
    /// </summary>
    public static YouTubeAccount? ReadAccount(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        JsonElement channel = Items(root).FirstOrDefault();
        if (channel.ValueKind != JsonValueKind.Object)
        {
            return new YouTubeAccount(string.Empty, null);
        }

        JsonElement related = Property(Property(channel, "contentDetails"), "relatedPlaylists");
        string? likes = Text(related, "likes");
        return new YouTubeAccount(
            Text(Property(channel, "snippet"), "title") ?? string.Empty,
            string.IsNullOrWhiteSpace(likes) ? null : likes,
            Text(channel, "id"));
    }

    public static YouTubePage<YouTubePlaylist>? ReadPlaylists(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        return new YouTubePage<YouTubePlaylist>(
            [.. Items(root).Select(ReadPlaylist).OfType<YouTubePlaylist>()],
            NextPageTokenOf(root),
            TotalOf(root));
    }

    public static YouTubePlaylist? ReadPlaylist(JsonElement item)
    {
        if (item.ValueKind != JsonValueKind.Object || Text(item, "id") is not { } id)
        {
            return null;
        }

        JsonElement snippet = Property(item, "snippet");
        return new YouTubePlaylist(
            id,
            Text(snippet, "title") ?? string.Empty,
            Text(snippet, "channelTitle"),
            Integer(Property(item, "contentDetails"), "itemCount"),
            ThumbnailOf(snippet));
    }

    /// <summary>
    /// The video IDs of a page of <c>playlistItems</c>, in the order of the playlist.
    /// </summary>
    public static YouTubePage<string>? ReadVideoIds(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        return new YouTubePage<string>(
            [.. Items(root)
                .Select(item => Text(Property(item, "contentDetails"), "videoId")
                    ?? Text(Property(Property(item, "snippet"), "resourceId"), "videoId"))
                .OfType<string>()],
            NextPageTokenOf(root),
            TotalOf(root));
    }

    /// <summary>
    /// The videos of <c>videos?id=...</c>; deleted and private videos are missing from the answer.
    /// </summary>
    public static IReadOnlyList<YouTubeVideo> ReadVideos(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            return [];
        }

        return [.. Items(root).Select(ReadVideo).OfType<YouTubeVideo>()];
    }

    private static YouTubeVideo? ReadVideo(JsonElement item)
    {
        if (item.ValueKind != JsonValueKind.Object || Text(item, "id") is not { } id)
        {
            return null;
        }

        JsonElement snippet = Property(item, "snippet");
        return new YouTubeVideo(
            id,
            Text(snippet, "title") ?? string.Empty,
            Text(snippet, "channelTitle"),
            Text(snippet, "description"),
            DurationOf(Text(Property(item, "contentDetails"), "duration")),
            Text(snippet, "categoryId"));
    }

    /// <summary>
    /// A length in ISO 8601 (e.g. <c>PT3M21S</c>); <c>null</c> for none, zero or an unreadable one.
    /// </summary>
    internal static TimeSpan? DurationOf(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        try
        {
            var duration = XmlConvert.ToTimeSpan(value);
            return duration > TimeSpan.Zero ? duration : null;
        }
        catch (FormatException)
        {
            return null;
        }
        catch (OverflowException)
        {
            return null;
        }
    }

    private static string? ThumbnailOf(JsonElement snippet)
    {
        JsonElement thumbnails = Property(snippet, "thumbnails");
        return _thumbnailSizes
            .Select(size => Text(Property(thumbnails, size), "url"))
            .FirstOrDefault(url => url is not null
                && Uri.TryCreate(url, UriKind.Absolute, out Uri? uri)
                && uri.Scheme == Uri.UriSchemeHttps);
    }

    private static IEnumerable<JsonElement> Items(JsonElement root)
    {
        return Property(root, "items") is { ValueKind: JsonValueKind.Array } items
            ? items.EnumerateArray()
            : [];
    }

    private static string? NextPageTokenOf(JsonElement root)
    {
        return Text(root, "nextPageToken");
    }

    private static int? TotalOf(JsonElement root)
    {
        return Integer(Property(root, "pageInfo"), "totalResults");
    }

    private static JsonElement Property(JsonElement element, string name)
    {
        return element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out JsonElement value)
            ? value
            : default;
    }

    private static string? Text(JsonElement element, string name)
    {
        return Property(element, name) is { ValueKind: JsonValueKind.String } value
            && value.GetString() is { Length: > 0 } text
            ? text
            : null;
    }

    private static int? Integer(JsonElement element, string name)
    {
        return Property(element, name) is { ValueKind: JsonValueKind.Number } value
            && value.TryGetInt32(out int number)
            && number >= 0
            ? number
            : null;
    }
}
