using System.Collections.Concurrent;
using System.Collections.Specialized;
using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Web;

namespace WaveMP.Testing.Http;

/// <summary>
/// A song of a fake media server.
/// </summary>
/// <param name="Id">Its id at the server.</param>
/// <param name="Title">The title.</param>
/// <param name="Artist">The artist of the song.</param>
/// <param name="Album">The album.</param>
/// <param name="Duration">The duration.</param>
/// <param name="Path">The path of its file on the server.</param>
/// <param name="Stars">The rating of the account in stars (0 to 5, 0 for none).</param>
/// <param name="PlayCount">How often the account played it.</param>
/// <param name="LastPlayed">When the account played it the last time.</param>
/// <param name="IsVideo">Whether it is a video (no song).</param>
public sealed record FakeMediaSong(
    string Id,
    string Title,
    string Artist,
    string Album,
    TimeSpan Duration,
    string Path,
    int Stars = 0,
    int PlayCount = 0,
    DateTimeOffset? LastPlayed = null,
    bool IsVideo = false);

/// <summary>
/// A playlist of a fake media server with the ids of its songs.
/// </summary>
public sealed record FakeMediaPlaylist(string Id, string Name, List<string> SongIds, string Owner = "anna");

/// <summary>
/// What the fakes of the media servers share: the songs and playlists of one account, the requests they received and
/// the JSON answers. Each fake answers only below its base address on a <see cref="SimulatedWebHandler"/>; no request
/// leaves the process.
/// </summary>
public abstract class FakeMediaServer
{
    protected FakeMediaServer(SimulatedWebHandler web, string baseUrl)
    {
        ArgumentNullException.ThrowIfNull(web);
        BaseUrl = baseUrl;
        web.On(
            url => url.AbsoluteUri.StartsWith(baseUrl, StringComparison.OrdinalIgnoreCase),
            request =>
            {
                Requests.Enqueue(request.RequestUri!.PathAndQuery);
                return Answer(request);
            });
    }

    /// <summary>
    /// The address the server answers below, ending with <c>/</c>.
    /// </summary>
    public string BaseUrl { get; }

    public Dictionary<string, FakeMediaSong> Songs { get; } = new(StringComparer.Ordinal);

    public List<FakeMediaPlaylist> Playlists { get; } = [];

    /// <summary>
    /// The paths and queries of the requests, in order.
    /// </summary>
    public ConcurrentQueue<string> Requests { get; } = new();

    public FakeMediaSong AddSong(
        string id,
        string title,
        string artist,
        string album = "Album",
        int seconds = 200,
        string? path = null,
        int stars = 0,
        int playCount = 0,
        DateTimeOffset? lastPlayed = null,
        bool isVideo = false)
    {
        FakeMediaSong song = new(
            id,
            title,
            artist,
            album,
            TimeSpan.FromSeconds(seconds),
            path ?? $"/music/{artist}/{album}/{title}.flac",
            stars,
            playCount,
            lastPlayed,
            isVideo);
        Songs[id] = song;
        return song;
    }

    public FakeMediaPlaylist AddPlaylist(string id, string name, params string[] songIds)
    {
        FakeMediaPlaylist playlist = new(id, name, [.. songIds]);
        Playlists.Add(playlist);
        return playlist;
    }

    protected abstract HttpResponseMessage Answer(HttpRequestMessage request);

    protected string RelativePathOf(HttpRequestMessage request)
    {
        string path = request.RequestUri!.AbsolutePath;
        string basePath = new Uri(BaseUrl).AbsolutePath;
        return path.Length >= basePath.Length ? path[basePath.Length..] : string.Empty;
    }

    protected IEnumerable<FakeMediaSong> SongsOf(FakeMediaPlaylist playlist)
    {
        return playlist.SongIds.Select(id => Songs.GetValueOrDefault(id)).OfType<FakeMediaSong>();
    }

    protected static NameValueCollection QueryOf(HttpRequestMessage request)
    {
        return HttpUtility.ParseQueryString(request.RequestUri!.Query);
    }

    protected static int IntOf(string? value, int fallback)
    {
        return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number)
            ? number
            : fallback;
    }

    public static HttpResponseMessage Json(object body, HttpStatusCode status = HttpStatusCode.OK)
    {
        return new HttpResponseMessage(status)
        {
            Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json"),
        };
    }

    public static HttpResponseMessage Status(HttpStatusCode status)
    {
        return new HttpResponseMessage(status);
    }
}

/// <summary>
/// A fake of the API of Plex Media Server: <c>/</c> with the name and machine identifier, the audio playlists
/// (<c>/playlists?playlistType=audio</c>), a playlist (<c>/playlists/{id}</c>) and its items
/// (<c>/playlists/{id}/items</c>), JSON answers in <c>MediaContainer</c>, paging with
/// <c>X-Plex-Container-Start</c> and <c>X-Plex-Container-Size</c> and the check of the token in the header
/// <c>X-Plex-Token</c>. Ratings are 0 to 10 (two per star), the last play in Unix seconds.
/// </summary>
public sealed class FakePlexServer(SimulatedWebHandler web, string baseUrl, string token)
    : FakeMediaServer(web, baseUrl)
{
    public string Token { get; set; } = token;

    public string FriendlyName { get; set; } = "Living Room";

    public string MachineIdentifier { get; set; } = "0123456789abcdef0123456789abcdef01234567";

    /// <summary>
    /// The playlists of videos, which the audio list leaves out.
    /// </summary>
    public List<FakeMediaPlaylist> VideoPlaylists { get; } = [];

    protected override HttpResponseMessage Answer(HttpRequestMessage request)
    {
        if (!request.Headers.TryGetValues("X-Plex-Token", out IEnumerable<string>? tokens) || tokens.First() != Token)
        {
            return Status(HttpStatusCode.Unauthorized);
        }

        string path = RelativePathOf(request);
        NameValueCollection query = QueryOf(request);
        int start = IntOf(query["X-Plex-Container-Start"], 0);
        int size = IntOf(query["X-Plex-Container-Size"], int.MaxValue);
        string[] parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        switch (parts)
        {
            case []:
                return Json(new
                {
                    MediaContainer = new { friendlyName = FriendlyName, machineIdentifier = MachineIdentifier },
                });
            case ["playlists"]:
                List<FakeMediaPlaylist> audio = query["playlistType"] == "audio"
                    ? Playlists
                    : [.. Playlists, .. VideoPlaylists];
                object[] items = [.. audio.Skip(start).Take(size).Select(PlaylistOf)];
                return Json(new
                {
                    MediaContainer = new { size = items.Length, totalSize = audio.Count, Metadata = items },
                });
            case ["playlists", string id]:
                return FindPlaylist(id) is { } playlist
                    ? Json(new { MediaContainer = new { size = 1, Metadata = new[] { PlaylistOf(playlist) } } })
                    : Status(HttpStatusCode.NotFound);
            case ["playlists", string id, "items"]:
                if (FindPlaylist(id) is not { } found)
                {
                    return Status(HttpStatusCode.NotFound);
                }

                FakeMediaSong[] songs = [.. SongsOf(found)];
                object[] page = [.. songs.Skip(start).Take(size).Select(TrackOf)];
                return Json(new
                {
                    MediaContainer = new { size = page.Length, totalSize = songs.Length, Metadata = page },
                });
            default:
                return Status(HttpStatusCode.NotFound);
        }
    }

    private FakeMediaPlaylist? FindPlaylist(string id)
    {
        return Playlists.Concat(VideoPlaylists).FirstOrDefault(playlist => playlist.Id == id);
    }

    private object PlaylistOf(FakeMediaPlaylist playlist)
    {
        return new
        {
            ratingKey = playlist.Id,
            key = $"/playlists/{playlist.Id}/items",
            type = "playlist",
            title = playlist.Name,
            playlistType = VideoPlaylists.Contains(playlist) ? "video" : "audio",
            smart = false,
            leafCount = playlist.SongIds.Count,
        };
    }

    private static Dictionary<string, object> TrackOf(FakeMediaSong song)
    {
        Dictionary<string, object> track = new()
        {
            ["ratingKey"] = song.Id,
            ["type"] = song.IsVideo ? "clip" : "track",
            ["title"] = song.Title,
            ["grandparentTitle"] = song.Artist,
            ["parentTitle"] = song.Album,
            ["duration"] = (long)song.Duration.TotalMilliseconds,
            ["Media"] = new[] { new { Part = new[] { new { file = song.Path } } } },
        };
        if (song.Stars > 0)
        {
            track["userRating"] = song.Stars * 2.0;
        }

        if (song.PlayCount > 0)
        {
            track["viewCount"] = song.PlayCount;
        }

        if (song.LastPlayed is { } last)
        {
            track["lastViewedAt"] = last.ToUnixTimeSeconds();
        }

        return track;
    }
}

/// <summary>
/// A fake of the API of Jellyfin (or of Emby, with <paramref name="emby"/>): <c>/System/Info</c>, the users
/// (<c>/Users</c>, <c>/Users/Me</c>, <c>/Users/{id}</c>), the playlists of a user (items of type <c>Playlist</c>:
/// Jellyfin <c>/Items?UserId=</c>, Emby <c>/Users/{id}/Items</c>), a playlist (Jellyfin <c>/Items/{id}</c>, Emby
/// <c>/Users/{user}/Items/{id}</c>) and its items (<c>/Playlists/{id}/Items</c>), paged with <c>StartIndex</c> and
/// <c>Limit</c>. Checks the API key: Jellyfin in <c>Authorization: MediaBrowser Token="…"</c>, Emby in
/// <c>X-Emby-Token</c>.
/// </summary>
public sealed class FakeJellyfinServer(SimulatedWebHandler web, string baseUrl, string apiKey, bool emby = false)
    : FakeMediaServer(web, baseUrl)
{
    public string ApiKey { get; set; } = apiKey;

    public string ServerName { get; set; } = "Home";

    public string ServerId { get; set; } = "f1e2d3c4b5a697887766554433221100";

    /// <summary>
    /// The users by name with their ids.
    /// </summary>
    public Dictionary<string, string> Users { get; } = new(StringComparer.Ordinal)
    {
        ["Anna"] = "a0b1c2d3e4f5a6b7c8d9e0f1a2b3c4d5",
    };

    /// <summary>
    /// The key belongs to this user instead of the server: <c>/Users</c> answers 403, <c>/Users/Me</c> names the
    /// user.
    /// </summary>
    public string? KeyOfUser { get; set; }

    protected override HttpResponseMessage Answer(HttpRequestMessage request)
    {
        if (!Authorized(request))
        {
            return Status(HttpStatusCode.Unauthorized);
        }

        NameValueCollection query = QueryOf(request);
        string[] parts = RelativePathOf(request).Split('/', StringSplitOptions.RemoveEmptyEntries);
        switch (parts)
        {
            case ["System", "Info"]:
                return Json(new { ServerName, Id = ServerId, Version = "10.11.0" });
            case ["Users"]:
                return KeyOfUser is null
                    ? Json(Users.Select(user => new { Name = user.Key, Id = user.Value }).ToArray())
                    : Status(HttpStatusCode.Forbidden);
            case ["Users", "Me"]:
                return KeyOfUser is { } own && Users.TryGetValue(own, out string? ownId)
                    ? Json(new { Name = own, Id = ownId })
                    : Status(HttpStatusCode.BadRequest);
            case ["Users", string userId]:
                return Users.FirstOrDefault(user => user.Value == userId) is { Key: { } name }
                    ? Json(new { Name = name, Id = userId })
                    : Status(HttpStatusCode.NotFound);
            case ["Items"] when !emby:
                return ListPlaylists(query["UserId"], query);
            case ["Users", string userId, "Items"] when emby:
                return ListPlaylists(userId, query);
            case ["Items", string id] when !emby:
                return Playlist(query["UserId"], id);
            case ["Users", string userId, "Items", string id] when emby:
                return Playlist(userId, id);
            case ["Playlists", string id, "Items"]:
                if (Playlists.FirstOrDefault(playlist => playlist.Id == id) is not { } found
                    || !Users.ContainsValue(query["UserId"] ?? string.Empty))
                {
                    return Status(HttpStatusCode.NotFound);
                }

                FakeMediaSong[] songs = [.. SongsOf(found)];
                int start = IntOf(query["StartIndex"], 0);
                int limit = IntOf(query["Limit"], int.MaxValue);
                bool withPath = (query["Fields"] ?? string.Empty).Contains("Path", StringComparison.Ordinal);
                return Json(new
                {
                    Items = songs.Skip(start).Take(limit).Select(song => ItemOf(song, withPath)).ToArray(),
                    TotalRecordCount = songs.Length,
                    StartIndex = start,
                });
            default:
                return Status(HttpStatusCode.NotFound);
        }
    }

    private bool Authorized(HttpRequestMessage request)
    {
        if (emby)
        {
            return request.Headers.TryGetValues("X-Emby-Token", out IEnumerable<string>? keys)
                && keys.First() == ApiKey;
        }

        return request.Headers.TryGetValues("Authorization", out IEnumerable<string>? values)
            && values.First() is { } header
            && header.StartsWith("MediaBrowser ", StringComparison.Ordinal)
            && header.Contains($"Token=\"{ApiKey}\"", StringComparison.Ordinal);
    }

    private HttpResponseMessage ListPlaylists(string? userId, NameValueCollection query)
    {
        if (!Users.ContainsValue(userId ?? string.Empty) || query["IncludeItemTypes"] != "Playlist")
        {
            return Status(HttpStatusCode.BadRequest);
        }

        int start = IntOf(query["StartIndex"], 0);
        int limit = IntOf(query["Limit"], int.MaxValue);
        return Json(new
        {
            Items = Playlists.Skip(start).Take(limit).Select(playlist => new
            {
                playlist.Name,
                playlist.Id,
                Type = "Playlist",
                MediaType = "Audio",
                ChildCount = playlist.SongIds.Count,
            }).ToArray(),
            TotalRecordCount = Playlists.Count,
            StartIndex = start,
        });
    }

    private HttpResponseMessage Playlist(string? userId, string id)
    {
        return Users.ContainsValue(userId ?? string.Empty)
            && Playlists.FirstOrDefault(playlist => playlist.Id == id) is { } playlist
            ? Json(new { playlist.Name, playlist.Id, Type = "Playlist", MediaType = "Audio" })
            : Status(HttpStatusCode.NotFound);
    }

    private static Dictionary<string, object?> ItemOf(FakeMediaSong song, bool withPath)
    {
        Dictionary<string, object?> item = new()
        {
            ["Name"] = song.Title,
            ["Id"] = song.Id,
            ["Type"] = song.IsVideo ? "MusicVideo" : "Audio",
            ["Artists"] = new[] { song.Artist },
            ["AlbumArtist"] = song.Artist,
            ["Album"] = song.Album,
            ["RunTimeTicks"] = song.Duration.Ticks,
            ["UserData"] = new Dictionary<string, object?>
            {
                ["PlayCount"] = song.PlayCount,
                ["Played"] = song.PlayCount > 0,
                ["IsFavorite"] = song.Stars >= 4,
                ["LastPlayedDate"] = song.LastPlayed?.UtcDateTime.ToString("O", CultureInfo.InvariantCulture),
            },
        };
        if (withPath)
        {
            item["Path"] = song.Path;
        }

        return item;
    }
}

/// <summary>
/// A fake of the Subsonic API as OpenSubsonic servers such as Navidrome offer it: <c>ping</c>, <c>getPlaylists</c>
/// and <c>getPlaylist</c> below <c>/rest/</c>, JSON answers in <c>subsonic-response</c> with the errors of the API
/// (code 40 for a wrong user or token, 41 if the token method is not supported, 70 for an item that does not
/// exist), and the check of the token method: <c>t</c> is md5(password + <c>s</c>).
/// </summary>
public sealed class FakeSubsonicServer(SimulatedWebHandler web, string baseUrl, string userName, string password)
    : FakeMediaServer(web, baseUrl)
{
    public string UserName { get; set; } = userName;

    public string Password { get; set; } = password;

    /// <summary>
    /// The server only accepts the password in the request (e.g. with LDAP) and answers the token method with 41.
    /// </summary>
    public bool TokenUnsupported { get; set; }

    /// <summary>
    /// The salts of the requests, in order.
    /// </summary>
    public ConcurrentQueue<string> Salts { get; } = new();

    protected override HttpResponseMessage Answer(HttpRequestMessage request)
    {
        NameValueCollection query = QueryOf(request);
        if (query["f"] != "json")
        {
            return Status(HttpStatusCode.BadRequest);
        }

        if (query["p"] is not null)
        {
            return Error(42, "Password authentication is not supported by WaveMP's fake.");
        }

        if (TokenUnsupported)
        {
            return Error(41, "Token authentication not supported for LDAP users.");
        }

        string salt = query["s"] ?? string.Empty;
        Salts.Enqueue(salt);
        if (query["u"] != UserName || salt.Length < 6 || query["t"] != TokenOf(Password, salt))
        {
            return Error(40, "Wrong username or password");
        }

        string method = RelativePathOf(request) switch
        {
            { } path when path.StartsWith("rest/", StringComparison.Ordinal) => path[5..].Replace(
                ".view",
                string.Empty,
                StringComparison.Ordinal),
            _ => string.Empty,
        };
        switch (method)
        {
            case "ping":
                return Ok([]);
            case "getPlaylists":
                return Ok(new Dictionary<string, object>
                {
                    ["playlists"] = new
                    {
                        playlist = Playlists.Select(playlist => new
                        {
                            id = playlist.Id,
                            name = playlist.Name,
                            owner = playlist.Owner,
                            @public = false,
                            songCount = playlist.SongIds.Count,
                            duration = SongsOf(playlist).Sum(song => (int)song.Duration.TotalSeconds),
                        }).ToArray(),
                    },
                });
            case "getPlaylist":
                if (Playlists.FirstOrDefault(playlist => playlist.Id == query["id"]) is not { } found)
                {
                    return Error(70, "Playlist not found");
                }

                return Ok(new Dictionary<string, object>
                {
                    ["playlist"] = new
                    {
                        id = found.Id,
                        name = found.Name,
                        owner = found.Owner,
                        songCount = found.SongIds.Count,
                        entry = SongsOf(found).Select(EntryOf).ToArray(),
                    },
                });
            default:
                return Error(0, "Unknown method");
        }
    }

    public static string TokenOf(string password, string salt)
    {
        // The Subsonic API prescribes MD5 for the token.
#pragma warning disable CA5351
        return Convert.ToHexStringLower(MD5.HashData(Encoding.UTF8.GetBytes(password + salt)));
#pragma warning restore CA5351
    }

    private static Dictionary<string, object?> EntryOf(FakeMediaSong song)
    {
        Dictionary<string, object?> entry = new()
        {
            ["id"] = song.Id,
            ["isDir"] = false,
            ["title"] = song.Title,
            ["album"] = song.Album,
            ["artist"] = song.Artist,
            ["artists"] = new[] { new { id = "ar-" + song.Artist, name = song.Artist } },
            ["duration"] = (int)song.Duration.TotalSeconds,
            ["path"] = song.Path.TrimStart('/'),
            ["isVideo"] = song.IsVideo,
            ["type"] = song.IsVideo ? "video" : "music",
            ["playCount"] = song.PlayCount,
        };
        if (song.Stars > 0)
        {
            entry["userRating"] = song.Stars;
        }

        if (song.LastPlayed is { } last)
        {
            entry["played"] = last.UtcDateTime.ToString("O", CultureInfo.InvariantCulture);
        }

        return entry;
    }

    private static HttpResponseMessage Ok(Dictionary<string, object> content)
    {
        content["status"] = "ok";
        content["version"] = "1.16.1";
        content["type"] = "navidrome";
        content["serverVersion"] = "0.53.3";
        content["openSubsonic"] = true;
        return Json(new Dictionary<string, object> { ["subsonic-response"] = content });
    }

    private static HttpResponseMessage Error(int code, string message)
    {
        return Json(new Dictionary<string, object>
        {
            ["subsonic-response"] = new Dictionary<string, object>
            {
                ["status"] = "failed",
                ["version"] = "1.16.1",
                ["type"] = "navidrome",
                ["openSubsonic"] = true,
                ["error"] = new { code, message },
            },
        });
    }
}
