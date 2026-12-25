using System.Text.Json;
using WaveMP.Core.StreamingServices.Results;
using WaveMP.Core.StreamingServices.YouTube.Models;

namespace WaveMP.Core.StreamingServices.YouTube;

internal sealed class YouTubeLibrary(YouTubeAccess access, IYouTubeApiClient api) : IYouTubeLibrary
{
    public Task<StreamingResult<YouTubeAccount>> GetAccountAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return CallAsync(
            userId,
            "channels?part=snippet,contentDetails&mine=true",
            YouTubeJson.ReadAccount,
            cancellationToken);
    }

    public async Task<StreamingResult<YouTubePage<YouTubePlaylist>>> GetPlaylistsAsync(
        Guid userId,
        string? pageToken,
        int limit,
        CancellationToken cancellationToken = default)
    {
        limit = Math.Clamp(limit, 1, IYouTubeLibrary.MaxPageSize);
        StreamingResult<YouTubePage<YouTubePlaylist>> page = await CallAsync(
            userId,
            $"playlists?part=snippet,contentDetails&mine=true&maxResults={limit}{PageTokenOf(pageToken)}",
            YouTubeJson.ReadPlaylists,
            cancellationToken);

        // An account without a channel has no playlists; the API says so with a 404.
        return page.Status == StreamingStatus.NotFound
            ? StreamingResult<YouTubePage<YouTubePlaylist>>.Done(new YouTubePage<YouTubePlaylist>([], null, 0))
            : page;
    }

    public async Task<StreamingResult<YouTubePlaylist>> GetPlaylistAsync(
        Guid userId,
        string playlistId,
        CancellationToken cancellationToken = default)
    {
        StreamingResult<YouTubePage<YouTubePlaylist>> page = await CallAsync(
            userId,
            $"playlists?part=snippet,contentDetails&id={Uri.EscapeDataString(playlistId)}&maxResults=1",
            YouTubeJson.ReadPlaylists,
            cancellationToken);
        if (!page.IsDone)
        {
            return page.As<YouTubePlaylist>();
        }

        return page.Value.Items.FirstOrDefault(playlist => playlist.Id == playlistId) is { } found
            ? StreamingResult<YouTubePlaylist>.Done(found)
            : StreamingResult<YouTubePlaylist>.Failed(StreamingStatus.NotFound);
    }

    public async Task<StreamingResult<YouTubePage<YouTubeVideo>>> GetPlaylistVideosAsync(
        Guid userId,
        string playlistId,
        string? pageToken,
        CancellationToken cancellationToken = default)
    {
        StreamingResult<YouTubePage<string>> ids = await CallAsync(
            userId,
            $"playlistItems?part=contentDetails&playlistId={Uri.EscapeDataString(playlistId)}"
                + $"&maxResults={IYouTubeLibrary.MaxPageSize}{PageTokenOf(pageToken)}",
            YouTubeJson.ReadVideoIds,
            cancellationToken);
        if (!ids.IsDone)
        {
            return ids.As<YouTubePage<YouTubeVideo>>();
        }

        string[] wanted = [.. ids.Value.Items.Distinct(StringComparer.Ordinal)];
        if (wanted.Length == 0)
        {
            return StreamingResult<YouTubePage<YouTubeVideo>>.Done(
                new YouTubePage<YouTubeVideo>([], ids.Value.NextPageToken, ids.Value.Total));
        }

        StreamingResult<VideoList> videos = await CallAsync(
            userId,
            $"videos?part=snippet,contentDetails&id={string.Join(',', wanted.Select(Uri.EscapeDataString))}"
                + $"&maxResults={IYouTubeLibrary.MaxPageSize}",
            root => new VideoList(YouTubeJson.ReadVideos(root)),
            cancellationToken);
        if (!videos.IsDone)
        {
            return videos.As<YouTubePage<YouTubeVideo>>();
        }

        var byId = videos.Value.Items
            .GroupBy(video => video.Id, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
        return StreamingResult<YouTubePage<YouTubeVideo>>.Done(new YouTubePage<YouTubeVideo>(
            [.. ids.Value.Items.Select(id => byId.GetValueOrDefault(id)).OfType<YouTubeVideo>()],
            ids.Value.NextPageToken,
            ids.Value.Total));
    }

    /// <summary>
    /// Sends a request with the access token of the profile. A token YouTube refuses is refreshed once; a fresh token
    /// that is refused as well marks the connection as failed.
    /// </summary>
    private async Task<StreamingResult<T>> CallAsync<T>(
        Guid userId,
        string pathAndQuery,
        Func<JsonElement, T?> read,
        CancellationToken cancellationToken)
        where T : class
    {
        StreamingResult<string> token = await access.GetAccessTokenAsync(userId, false, cancellationToken);
        if (!token.IsDone)
        {
            return token.As<T>();
        }

        YouTubeApiResponse response = await api.GetAsync(token.Value, pathAndQuery, cancellationToken);
        if (response.Outcome == YouTubeApiOutcome.Unauthorized)
        {
            token = await access.GetAccessTokenAsync(userId, true, cancellationToken);
            if (!token.IsDone)
            {
                return token.As<T>();
            }

            response = await api.GetAsync(token.Value, pathAndQuery, cancellationToken);
            if (response.Outcome == YouTubeApiOutcome.Unauthorized)
            {
                await access.FailAsync(userId, cancellationToken);
                return StreamingResult<T>.Failed(StreamingStatus.AuthorizationFailed);
            }
        }

        return response.Outcome switch
        {
            YouTubeApiOutcome.Ok => read(response.Body) is { } value
                ? StreamingResult<T>.Done(value)
                : StreamingResult<T>.Failed(StreamingStatus.Unavailable),
            YouTubeApiOutcome.NotEnabled => StreamingResult<T>.Failed(StreamingStatus.NotConfigured),
            YouTubeApiOutcome.Forbidden => StreamingResult<T>.Failed(StreamingStatus.Restricted),
            YouTubeApiOutcome.NotFound => StreamingResult<T>.Failed(StreamingStatus.NotFound),
            YouTubeApiOutcome.RateLimited => StreamingResult<T>.Failed(
                StreamingStatus.RateLimited,
                response.RetryAfter),
            _ => StreamingResult<T>.Failed(StreamingStatus.Unavailable),
        };
    }

    private static string PageTokenOf(string? pageToken)
    {
        return string.IsNullOrEmpty(pageToken) ? string.Empty : $"&pageToken={Uri.EscapeDataString(pageToken)}";
    }

    private sealed record VideoList(IReadOnlyList<YouTubeVideo> Items);
}
