using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WaveMP.Core.OnlineMetadata.Options;

namespace WaveMP.Core.OnlineMetadata.Clients;

/// <summary>
/// Calls <c>POST https://ws.audioscrobbler.com/2.0/</c> with the methods <c>track.getTopTags</c> and
/// <c>artist.getTopTags</c> in a form and JSON answers. Last.fm names errors in the content (e.g. 6 for an unknown
/// track or artist, which is an empty list here).
/// </summary>
internal sealed class LastFmTagClient(
    OnlineRequestSender sender,
    IOptions<ArtistLookupClientOptions> options,
    ILogger<LastFmTagClient> logger) : ILastFmTagClient
{
    /// <summary>
    /// The error code of Last.fm for an unknown track or artist.
    /// </summary>
    internal const int NotFoundError = 6;

    /// <summary>
    /// Most tags of one answer that are used.
    /// </summary>
    internal const int MaxTags = 50;

    /// <summary>
    /// The address of the API.
    /// </summary>
    internal static readonly Uri ApiUrl = new($"https://{OnlineHostAllowlist.LastFm}/2.0/");

    public Task<OnlineResponse<IReadOnlyList<OnlineGenre>>> GetTrackTagsAsync(
        string artist,
        string title,
        string apiKey,
        CancellationToken cancellationToken = default)
    {
        return GetTagsAsync(
            [
                new("method", "track.getTopTags"),
                new("artist", artist.Trim()),
                new("track", title.Trim()),
            ],
            apiKey,
            cancellationToken);
    }

    public Task<OnlineResponse<IReadOnlyList<OnlineGenre>>> GetArtistTagsAsync(
        string artist,
        string apiKey,
        CancellationToken cancellationToken = default)
    {
        return GetTagsAsync(
            [new("method", "artist.getTopTags"), new("artist", artist.Trim())],
            apiKey,
            cancellationToken);
    }

    /// <summary>
    /// The tags of an answer, the strongest first, or <c>null</c> if it cannot be read or names an error other than
    /// an unknown track or artist.
    /// </summary>
    internal static IReadOnlyList<OnlineGenre>? Read(byte[] content)
    {
        try
        {
            using var document = JsonDocument.Parse(content);
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            if (root.TryGetProperty("error", out JsonElement error))
            {
                return error.TryGetInt32(out int code) && code == NotFoundError ? [] : null;
            }

            if (!root.TryGetProperty("toptags", out JsonElement top) || top.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            if (!top.TryGetProperty("tag", out JsonElement tags))
            {
                return [];
            }

            // Last.fm sends a single tag as object instead of a list.
            IEnumerable<JsonElement> entries = tags.ValueKind switch
            {
                JsonValueKind.Array => tags.EnumerateArray(),
                JsonValueKind.Object => [tags],
                _ => [],
            };
            return
            [
                .. entries
                    .Select(TagOf)
                    .OfType<OnlineGenre>()
                    .OrderByDescending(tag => tag.Count)
                    .Take(MaxTags),
            ];
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private async Task<OnlineResponse<IReadOnlyList<OnlineGenre>>> GetTagsAsync(
        List<KeyValuePair<string, string>> form,
        string apiKey,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return OnlineResponse<IReadOnlyList<OnlineGenre>>.Failed(OnlineStatus.Unavailable);
        }

        form.Add(new("autocorrect", "1"));
        form.Add(new("api_key", apiKey.Trim()));
        form.Add(new("format", "json"));
        OnlineResponse<byte[]> response = await sender.SendAsync(
            new OnlineRequest(ApiUrl, OnlineGate.GenreLookup, options.Value.MaxJsonBytes)
            {
                Lane = OnlineLane.LastFm,
                Form = form,
                ReadsErrorAnswers = true,
            },
            cancellationToken);
        if (response.Status == OnlineStatus.NotFound)
        {
            return OnlineResponse<IReadOnlyList<OnlineGenre>>.Found([]);
        }

        if (!response.IsFound)
        {
            return OnlineResponse<IReadOnlyList<OnlineGenre>>.Failed(response);
        }

        if (Read(response.Value) is not { } tags)
        {
            logger.LogWarning("The answer of Last.fm to {Method} cannot be used", form[0].Value);
            return OnlineResponse<IReadOnlyList<OnlineGenre>>.Failed(OnlineStatus.Unavailable);
        }

        return OnlineResponse<IReadOnlyList<OnlineGenre>>.Found(tags);
    }

    private static OnlineGenre? TagOf(JsonElement tag)
    {
        if (tag.ValueKind != JsonValueKind.Object
            || !tag.TryGetProperty("name", out JsonElement name)
            || name.ValueKind != JsonValueKind.String
            || string.IsNullOrWhiteSpace(name.GetString()))
        {
            return null;
        }

        int count = tag.TryGetProperty("count", out JsonElement value)
            ? value.ValueKind switch
            {
                JsonValueKind.Number when value.TryGetInt32(out int number) => number,
                JsonValueKind.String when int.TryParse(
                    value.GetString(),
                    NumberStyles.Integer,
                    CultureInfo.InvariantCulture,
                    out int number) => number,
                _ => 0,
            }
            : 0;
        return new OnlineGenre(name.GetString()!.Trim(), Math.Clamp(count, 0, 100));
    }
}
