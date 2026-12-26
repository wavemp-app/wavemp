using System.Collections.Concurrent;
using System.Collections.Specialized;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Web;

namespace WaveMP.Testing.Http;

/// <summary>
/// A fake of the official Google endpoints the import of YouTube playlists uses, on a
/// <see cref="SimulatedWebHandler"/>: the OAuth 2.0 token and revoke endpoints of Google and the read methods of the
/// YouTube Data API v3 (channels, playlists, playlistItems and videos), with paging by page token, the error answers
/// of the API and checks of the access token and of the PKCE verifier. Holds one account with its playlists and videos;
/// every token belongs to the channel the account had when it was issued, and revoking a token ends every token of that
/// channel (the whole grant), as at Google. No request leaves the process.
/// </summary>
public sealed class FakeYouTubeDataApi
{
    public const string TokenUrl = "https://oauth2.googleapis.com/token";
    public const string RevokeUrl = "https://oauth2.googleapis.com/revoke";
    public const string ApiUrl = "https://www.googleapis.com/youtube/v3/";

    /// <summary>
    /// The only authorization code the fake accepts.
    /// </summary>
    public const string ValidCode = "google-code";

    private readonly ConcurrentDictionary<string, string> _accessTokens = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, string> _refreshTokens = new(StringComparer.Ordinal);
    private int _issued;

    public FakeYouTubeDataApi(SimulatedWebHandler web, string clientId, string clientSecret)
    {
        ArgumentNullException.ThrowIfNull(web);
        ClientId = clientId;
        ClientSecret = clientSecret;
        web.On(url => url.AbsoluteUri == TokenUrl, Token);
        web.On(url => url.AbsoluteUri == RevokeUrl, Revoke);
        web.On(url => url.AbsoluteUri.StartsWith(ApiUrl, StringComparison.Ordinal), Api);
    }

    public string ClientId { get; set; }

    public string ClientSecret { get; set; }

    /// <summary>
    /// The name of the channel of the account; <c>null</c> for an account without a channel.
    /// </summary>
    public string? ChannelTitle { get; set; } = "Anna";

    /// <summary>
    /// The id of the channel of the account; tokens issued from now on belong to it.
    /// </summary>
    public string ChannelId { get; set; } = "UCanna";

    /// <summary>
    /// The PKCE challenge (S256) of the authorization the valid code belongs to; set, the code is only traded with its
    /// verifier. <c>null</c>: the code is traded without one.
    /// </summary>
    public string? CodeChallenge { get; set; }

    /// <summary>
    /// The playlist of the liked videos, as YouTube names it to the owner.
    /// </summary>
    public string LikesPlaylistId { get; set; } = "LL";

    public List<FakeYouTubePlaylist> Playlists { get; } = [];

    /// <summary>
    /// The videos by id; a video that is missing here is deleted or private and missing from the answers of
    /// <c>videos</c>.
    /// </summary>
    public Dictionary<string, FakeYouTubeVideo> Videos { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// The most items of a page, below the <c>maxResults</c> of the request; to test paging with few items.
    /// </summary>
    public int PageSize { get; set; } = 50;

    /// <summary>
    /// The API answers every request with 403 <c>quotaExceeded</c>, like a project whose daily quota is used up.
    /// </summary>
    public bool QuotaExceeded { get; set; }

    /// <summary>
    /// Google refuses refresh tokens (access removed by the user, or the refresh token expired).
    /// </summary>
    public bool RefuseRefresh { get; set; }

    /// <summary>
    /// The forms of the token requests, in order.
    /// </summary>
    public ConcurrentQueue<NameValueCollection> TokenForms { get; } = new();

    /// <summary>
    /// The tokens revoked at Google.
    /// </summary>
    public ConcurrentQueue<string> Revoked { get; } = new();

    /// <summary>
    /// The requests to the Data API (path and query), in order.
    /// </summary>
    public ConcurrentQueue<string> ApiRequests { get; } = new();

    /// <summary>
    /// Forgets every access token issued so far, so the next API request is refused with 401 until the client
    /// refreshes.
    /// </summary>
    public void ExpireAccessTokens()
    {
        _accessTokens.Clear();
    }

    /// <summary>
    /// The user allows the access on the page of the authorization address: from now on <see cref="ValidCode"/>
    /// belongs to it and is only traded with the verifier of its PKCE challenge; without a challenge with the method
    /// S256 it is not traded at all, as Google requires PKCE of this client. Returns the state of the address.
    /// </summary>
    public string Authorize(Uri authorizationUrl)
    {
        ArgumentNullException.ThrowIfNull(authorizationUrl);
        NameValueCollection query = HttpUtility.ParseQueryString(authorizationUrl.Query);
        CodeChallenge = query["code_challenge_method"] == "S256" && query["code_challenge"] is { Length: 43 } challenge
            ? challenge
            : "no PKCE challenge";
        return query["state"] ?? string.Empty;
    }

    public FakeYouTubePlaylist AddPlaylist(string id, string title, params string[] videoIds)
    {
        FakeYouTubePlaylist playlist = new(id, title, [.. videoIds]);
        Playlists.Add(playlist);
        return playlist;
    }

    public FakeYouTubeVideo AddVideo(
        string id,
        string title,
        string channelTitle,
        string description = "",
        string duration = "PT3M30S",
        string categoryId = "10")
    {
        FakeYouTubeVideo video = new(id, title, channelTitle, description, duration, categoryId);
        Videos[id] = video;
        return video;
    }

    private HttpResponseMessage Token(HttpRequestMessage request)
    {
        NameValueCollection form = HttpUtility.ParseQueryString(
            request.Content?.ReadAsStringAsync().GetAwaiter().GetResult() ?? string.Empty);
        TokenForms.Enqueue(form);
        if (form["client_id"] != ClientId || form["client_secret"] != ClientSecret)
        {
            return Json(
                """{"error": "invalid_client", "error_description": "Unauthorized"}""",
                HttpStatusCode.Unauthorized);
        }

        switch (form["grant_type"])
        {
            case "authorization_code"
                when form["code"] == ValidCode && IsVerifierOfTheChallenge(form["code_verifier"]):
                string refresh = $"google-refresh-{Interlocked.Increment(ref _issued)}";
                _refreshTokens[refresh] = ChannelId;
                return Issue(refresh, ChannelId);
            case "refresh_token" when !RefuseRefresh && form["refresh_token"] is { } token
                && _refreshTokens.TryGetValue(token, out string? channel):
                return Issue(null, channel);
            default:
                return Json(
                    """{"error": "invalid_grant", "error_description": "Bad Request"}""",
                    HttpStatusCode.BadRequest);
        }
    }

    private bool IsVerifierOfTheChallenge(string? verifier)
    {
        return CodeChallenge is null
            || (verifier is { Length: >= 43 and <= 128 }
                && Convert.ToBase64String(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)))
                    .TrimEnd('=').Replace('+', '-').Replace('/', '_') == CodeChallenge);
    }

    private HttpResponseMessage Issue(string? refreshToken, string channel)
    {
        string access = $"google-access-{Interlocked.Increment(ref _issued)}";
        _accessTokens[access] = channel;
        Dictionary<string, object> body = new()
        {
            ["access_token"] = access,
            ["expires_in"] = 3599,
            ["scope"] = "https://www.googleapis.com/auth/youtube.readonly",
            ["token_type"] = "Bearer",
        };
        if (refreshToken is not null)
        {
            body["refresh_token"] = refreshToken;
        }

        return Json(JsonSerializer.Serialize(body));
    }

    private HttpResponseMessage Revoke(HttpRequestMessage request)
    {
        NameValueCollection form = HttpUtility.ParseQueryString(
            request.Content?.ReadAsStringAsync().GetAwaiter().GetResult() ?? string.Empty);
        if (form["token"] is { } token)
        {
            Revoked.Enqueue(token);
            string? channel = _refreshTokens.TryGetValue(token, out string? ofRefresh) ? ofRefresh
                : _accessTokens.TryGetValue(token, out string? ofAccess) ? ofAccess
                : null;
            foreach (ConcurrentDictionary<string, string> tokens in new[] { _refreshTokens, _accessTokens })
            {
                foreach (string ofGrant in tokens.Where(entry => entry.Value == channel).Select(entry => entry.Key))
                {
                    tokens.TryRemove(ofGrant, out _);
                }
            }
        }

        return Json("{}");
    }

    private HttpResponseMessage Api(HttpRequestMessage request)
    {
        Uri url = request.RequestUri!;
        ApiRequests.Enqueue(url.PathAndQuery);
        if (request.Method != HttpMethod.Get)
        {
            return Error(HttpStatusCode.MethodNotAllowed, "methodNotAllowed");
        }

        if (request.Headers.Authorization is not { Scheme: "Bearer", Parameter: { } token }
            || !_accessTokens.TryGetValue(token, out string? channel))
        {
            return Error(HttpStatusCode.Unauthorized, "authError");
        }

        if (QuotaExceeded)
        {
            return Error(HttpStatusCode.Forbidden, "quotaExceeded");
        }

        NameValueCollection query = HttpUtility.ParseQueryString(url.Query);
        return url.AbsolutePath switch
        {
            "/youtube/v3/channels" when query["mine"] == "true" => Channels(channel),
            "/youtube/v3/playlists" when query["mine"] == "true" => MyPlaylists(query),
            "/youtube/v3/playlists" when query["id"] is { } id => PlaylistsById(id),
            "/youtube/v3/playlistItems" when query["playlistId"] is { } id => PlaylistItems(id, query),
            "/youtube/v3/videos" when query["id"] is { } ids => VideosById(ids),
            _ => Error(HttpStatusCode.BadRequest, "badRequest"),
        };
    }

    private HttpResponseMessage Channels(string channel)
    {
        object[] items = ChannelTitle is null
            ? []
            :
            [
                new
                {
                    kind = "youtube#channel",
                    id = channel,
                    snippet = new { title = ChannelTitle },
                    contentDetails = new { relatedPlaylists = new { likes = LikesPlaylistId, uploads = "UUanna" } },
                },
            ];
        return Json(JsonSerializer.Serialize(new
        {
            kind = "youtube#channelListResponse",
            pageInfo = new { totalResults = items.Length, resultsPerPage = 5 },
            items,
        }));
    }

    private HttpResponseMessage MyPlaylists(NameValueCollection query)
    {
        if (ChannelTitle is null)
        {
            return Error(HttpStatusCode.NotFound, "channelNotFound");
        }

        return Page(Playlists, query, PlaylistResource, "youtube#playlistListResponse");
    }

    private HttpResponseMessage PlaylistsById(string id)
    {
        object[] items = [.. Playlists.Where(playlist => playlist.Id == id).Select(PlaylistResource)];
        return Json(JsonSerializer.Serialize(new
        {
            kind = "youtube#playlistListResponse",
            pageInfo = new { totalResults = items.Length, resultsPerPage = 1 },
            items,
        }));
    }

    private HttpResponseMessage PlaylistItems(string playlistId, NameValueCollection query)
    {
        FakeYouTubePlaylist? playlist = playlistId == LikesPlaylistId
            ? Playlists.FirstOrDefault(entry => entry.Id == playlistId) ?? new FakeYouTubePlaylist(playlistId, "", [])
            : Playlists.FirstOrDefault(entry => entry.Id == playlistId);
        if (playlist is null)
        {
            return Error(HttpStatusCode.NotFound, "playlistNotFound");
        }

        return Page(
            playlist.VideoIds,
            query,
            videoId => new
            {
                kind = "youtube#playlistItem",
                id = $"item-{videoId}",
                contentDetails = new { videoId },
            },
            "youtube#playlistItemListResponse");
    }

    private HttpResponseMessage VideosById(string ids)
    {
        object[] items = [.. ids.Split(',')
            .Select(id => Videos.GetValueOrDefault(id))
            .OfType<FakeYouTubeVideo>()
            .Select(video => (object)new
            {
                kind = "youtube#video",
                id = video.Id,
                snippet = new
                {
                    title = video.Title,
                    description = video.Description,
                    channelTitle = video.ChannelTitle,
                    categoryId = video.CategoryId,
                },
                contentDetails = new { duration = video.Duration },
            })];
        return Json(JsonSerializer.Serialize(new
        {
            kind = "youtube#videoListResponse",
            pageInfo = new { totalResults = items.Length, resultsPerPage = items.Length },
            items,
        }));
    }

    private HttpResponseMessage Page<T>(
        IReadOnlyList<T> all,
        NameValueCollection query,
        Func<T, object> resource,
        string kind)
    {
        int size = Math.Min(PageSize, int.TryParse(query["maxResults"], out int max) ? Math.Clamp(max, 0, 50) : 5);
        int start = query["pageToken"] is { } token
            ? int.TryParse(token.Replace("page", string.Empty, StringComparison.Ordinal), out int index) ? index : -1
            : 0;
        if (start < 0 || start > all.Count)
        {
            return Error(HttpStatusCode.BadRequest, "invalidPageToken");
        }

        object[] items = [.. all.Skip(start).Take(size).Select(resource)];
        int next = start + size;
        Dictionary<string, object> body = new()
        {
            ["kind"] = kind,
            ["pageInfo"] = new { totalResults = all.Count, resultsPerPage = size },
            ["items"] = items,
        };
        if (next < all.Count)
        {
            body["nextPageToken"] = $"page{next}";
        }

        return Json(JsonSerializer.Serialize(body));
    }

    private object PlaylistResource(FakeYouTubePlaylist playlist)
    {
        return new
        {
            kind = "youtube#playlist",
            id = playlist.Id,
            snippet = new
            {
                title = playlist.Title,
                channelTitle = ChannelTitle,
                thumbnails = new
                {
                    @default = new { url = $"https://i.ytimg.com/vi/{playlist.Id}/default.jpg", width = 120 },
                    medium = new { url = $"https://i.ytimg.com/vi/{playlist.Id}/mqdefault.jpg", width = 320 },
                },
            },
            contentDetails = new { itemCount = playlist.VideoIds.Count },
        };
    }

    private static HttpResponseMessage Error(HttpStatusCode status, string reason)
    {
        return Json(
            JsonSerializer.Serialize(new
            {
                error = new
                {
                    code = (int)status,
                    message = reason,
                    errors = new[] { new { message = reason, domain = "youtube.api", reason } },
                },
            }),
            status);
    }

    private static HttpResponseMessage Json(string json, HttpStatusCode status = HttpStatusCode.OK)
    {
        return new HttpResponseMessage(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
    }
}

/// <summary>
/// A playlist of the fake account, with the ids of its videos in order.
/// </summary>
public sealed record FakeYouTubePlaylist(string Id, string Title, List<string> VideoIds);

/// <summary>
/// A video of the fake, with the data the API returns for it.
/// </summary>
public sealed record FakeYouTubeVideo(
    string Id,
    string Title,
    string ChannelTitle,
    string Description,
    string Duration,
    string CategoryId);
