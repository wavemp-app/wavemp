using System.Globalization;
using System.Text.Json;
using WaveMP.Core.StreamingServices.AppleMusic.Models;
using WaveMP.Core.StreamingServices.Results;

namespace WaveMP.Core.StreamingServices.AppleMusic;

internal sealed class AppleMusicLibrary(IAppleMusicDeveloperTokens developerTokens, IAppleMusicApiClient api)
    : IAppleMusicLibrary
{
    /// <summary>
    /// Size of the artwork of a playlist in a list row, in pixels.
    /// </summary>
    private const int ThumbnailSize = 120;

    public Task<StreamingResult<AppleMusicPage<AppleMusicLibraryPlaylist>>> GetPlaylistsAsync(
        string musicUserToken,
        int offset,
        int limit,
        CancellationToken cancellationToken = default)
    {
        return CallAsync(
            musicUserToken,
            $"me/library/playlists?{Paging(offset, limit)}",
            offset,
            false,
            ReadPlaylist,
            cancellationToken);
    }

    public async Task<StreamingResult<AppleMusicLibraryPlaylist>> GetPlaylistAsync(
        string musicUserToken,
        string playlistId,
        CancellationToken cancellationToken = default)
    {
        StreamingResult<AppleMusicPage<AppleMusicLibraryPlaylist>> result = await CallAsync(
            musicUserToken,
            $"me/library/playlists/{Uri.EscapeDataString(playlistId)}",
            0,
            false,
            ReadPlaylist,
            cancellationToken);
        if (!result.IsDone)
        {
            return result.As<AppleMusicLibraryPlaylist>();
        }

        return result.Value.Items.FirstOrDefault() is { } playlist
            ? StreamingResult<AppleMusicLibraryPlaylist>.Done(playlist)
            : StreamingResult<AppleMusicLibraryPlaylist>.Failed(StreamingStatus.NotFound);
    }

    public Task<StreamingResult<AppleMusicPage<AppleMusicLibrarySong>>> GetPlaylistSongsAsync(
        string musicUserToken,
        string playlistId,
        int offset,
        int limit,
        CancellationToken cancellationToken = default)
    {
        // Apple answers 404 for the songs of a playlist without songs.
        return CallAsync(
            musicUserToken,
            $"me/library/playlists/{Uri.EscapeDataString(playlistId)}/tracks?{Paging(offset, limit)}",
            offset,
            true,
            ReadSong,
            cancellationToken);
    }

    private async Task<StreamingResult<AppleMusicPage<T>>> CallAsync<T>(
        string musicUserToken,
        string path,
        int offset,
        bool emptyIfNotFound,
        Func<JsonElement, T?> read,
        CancellationToken cancellationToken)
        where T : class
    {
        StreamingResult<AppleMusicDeveloperToken> token = await developerTokens.GetAsync(cancellationToken);
        if (!token.IsDone)
        {
            return token.As<AppleMusicPage<T>>();
        }

        AppleMusicApiResponse response = await api.GetAsync(
            token.Value.Token,
            musicUserToken,
            path,
            cancellationToken);
        return response.Outcome switch
        {
            AppleMusicApiOutcome.Ok => StreamingResult<AppleMusicPage<T>>.Done(ReadPage(response.Body, offset, read)),
            AppleMusicApiOutcome.NotFound when emptyIfNotFound => StreamingResult<AppleMusicPage<T>>.Done(
                new AppleMusicPage<T>([], offset, offset, false)),
            AppleMusicApiOutcome.NotFound => StreamingResult<AppleMusicPage<T>>.Failed(StreamingStatus.NotFound),
            AppleMusicApiOutcome.Unauthorized => StreamingResult<AppleMusicPage<T>>.Failed(
                StreamingStatus.AuthorizationFailed),
            AppleMusicApiOutcome.RateLimited => StreamingResult<AppleMusicPage<T>>.Failed(
                StreamingStatus.RateLimited,
                response.RetryAfter),
            _ => StreamingResult<AppleMusicPage<T>>.Failed(StreamingStatus.Unavailable),
        };
    }

    /// <summary>
    /// A page of Apple (<c>data</c>, <c>next</c>, <c>meta.total</c>); resources that cannot be read are left out.
    /// </summary>
    internal static AppleMusicPage<T> ReadPage<T>(JsonElement root, int offset, Func<JsonElement, T?> read)
        where T : class
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            return new AppleMusicPage<T>([], offset, null, false);
        }

        List<T> items = [];
        int count = 0;
        if (root.TryGetProperty("data", out JsonElement data) && data.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement resource in data.EnumerateArray())
            {
                count++;
                if (read(resource) is { } item)
                {
                    items.Add(item);
                }
            }
        }

        int? total = root.TryGetProperty("meta", out JsonElement meta) ? Integer(meta, "total") : null;
        bool hasNext = Text(root, "next") is not null && count > 0;
        return new AppleMusicPage<T>(items, offset, total is { } value ? Math.Max(0, value) : null, hasNext);
    }

    internal static AppleMusicLibraryPlaylist? ReadPlaylist(JsonElement resource)
    {
        if (Text(resource, "id") is not { } id
            || !resource.TryGetProperty("attributes", out JsonElement attributes)
            || attributes.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        return new AppleMusicLibraryPlaylist(id, Text(attributes, "name") ?? string.Empty, ArtworkOf(attributes));
    }

    internal static AppleMusicLibrarySong? ReadSong(JsonElement resource)
    {
        if (resource.ValueKind != JsonValueKind.Object
            || !resource.TryGetProperty("attributes", out JsonElement attributes)
            || Text(attributes, "name") is not { } name)
        {
            return null;
        }

        int? milliseconds = Integer(attributes, "durationInMillis");
        return new AppleMusicLibrarySong(
            name,
            Text(attributes, "artistName"),
            Text(attributes, "albumName"),
            milliseconds is > 0 ? TimeSpan.FromMilliseconds(milliseconds.Value) : null);
    }

    private static string? ArtworkOf(JsonElement attributes)
    {
        if (!attributes.TryGetProperty("artwork", out JsonElement artwork) || Text(artwork, "url") is not { } url)
        {
            return null;
        }

        string size = ThumbnailSize.ToString(CultureInfo.InvariantCulture);
        string sized = url
            .Replace("{w}", size, StringComparison.Ordinal)
            .Replace("{h}", size, StringComparison.Ordinal);
        return Uri.TryCreate(sized, UriKind.Absolute, out Uri? parsed) && parsed.Scheme == Uri.UriSchemeHttps
            ? sized
            : null;
    }

    private static string Paging(int offset, int limit)
    {
        return string.Create(
            CultureInfo.InvariantCulture,
            $"offset={Math.Max(0, offset)}&limit={Math.Clamp(limit, 1, IAppleMusicLibrary.MaxPageSize)}");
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
}
