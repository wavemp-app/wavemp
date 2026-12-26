using System.Globalization;
using System.Text.Json;
using WaveMP.Core.StreamingServices.MediaServers.Models;
using WaveMP.Core.StreamingServices.Results;

namespace WaveMP.Core.StreamingServices.MediaServers;

/// <summary>
/// The API of Jellyfin and of Emby, which share it, with an API key: Jellyfin in the header
/// <c>Authorization: MediaBrowser Token="…"</c>, Emby in the header <c>X-Emby-Token</c>. The server
/// (<c>/System/Info</c>), its users (<c>/Users</c>, or <c>/Users/Me</c> for a key of a user), the playlists of the
/// user (items of type <c>Playlist</c>, paged with <c>StartIndex</c> and <c>Limit</c>) and their items
/// (<c>/Playlists/{id}/Items</c> with the field <c>Path</c>). A song (type <c>Audio</c>) names its artists, album,
/// duration in ticks of 100 ns, the path of its file and for the user its plays (<c>UserData.PlayCount</c>,
/// <c>UserData.LastPlayedDate</c>); there are no star ratings of songs.
/// </summary>
internal sealed class JellyfinClient(MediaServerHttp http, MediaServerKind kind) : IMediaServerClient
{
    /// <summary>
    /// Items per page of a playlist.
    /// </summary>
    public const int PageSize = 200;

    public MediaServerKind Kind { get; } = kind is MediaServerKind.Jellyfin or MediaServerKind.Emby
        ? kind
        : throw new ArgumentOutOfRangeException(nameof(kind), kind, "Not Jellyfin or Emby.");

    public async Task<MediaServerSignIn> SignInAsync(
        Uri address,
        MediaServerLogin login,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(login);
        if (login.UserName is not { Length: > 0 } userName)
        {
            return MediaServerSignIn.Of(MediaServerConnectStatus.UserNotFound);
        }

        MediaServerResponse info = await GetAsync(address, login.Secret, "System/Info", cancellationToken);
        if (info.Outcome != MediaServerOutcome.Ok)
        {
            return MediaServerSignIn.Of(info.Outcome);
        }

        if (MediaServerJson.Text(info.Body, "Id") is not { } serverId)
        {
            return MediaServerSignIn.Of(MediaServerConnectStatus.Unavailable);
        }

        // An API key of the server may list the users; a key of a user only names its own.
        MediaServerResponse users = await GetAsync(address, login.Secret, "Users", cancellationToken);
        IEnumerable<JsonElement> candidates;
        if (users.Outcome == MediaServerOutcome.Ok && users.Body.ValueKind == JsonValueKind.Array)
        {
            candidates = users.Body.EnumerateArray();
        }
        else if (users.Outcome == MediaServerOutcome.Forbidden)
        {
            MediaServerResponse me = await GetAsync(address, login.Secret, "Users/Me", cancellationToken);
            if (me.Outcome != MediaServerOutcome.Ok)
            {
                return MediaServerSignIn.Of(me.Outcome);
            }

            candidates = [me.Body];
        }
        else
        {
            return MediaServerSignIn.Of(users.Outcome);
        }

        JsonElement? user = candidates
            .Where(candidate => string.Equals(
                MediaServerJson.Text(candidate, "Name"),
                userName.Trim(),
                StringComparison.OrdinalIgnoreCase))
            .Select(candidate => (JsonElement?)candidate)
            .FirstOrDefault();
        if (user is not { } found || MediaServerJson.Text(found, "Id") is not { } userId)
        {
            return MediaServerSignIn.Of(MediaServerConnectStatus.UserNotFound);
        }

        return new MediaServerSignIn(
            MediaServerConnectStatus.Connected,
            new MediaServerIdentity(
                MediaServerJson.Text(info.Body, "ServerName") ?? Kind.ToString(),
                serverId,
                MediaServerJson.Text(found, "Name") ?? userName,
                userId,
                login.Secret));
    }

    public async Task<StreamingResult<MediaServerIdentity>> CheckAsync(
        MediaServerCredential credential,
        CancellationToken cancellationToken)
    {
        MediaServerResponse info = await GetAsync(credential, "System/Info", cancellationToken);
        if (info.Outcome != MediaServerOutcome.Ok)
        {
            return MediaServerResults.Failed<MediaServerIdentity>(info);
        }

        if (MediaServerJson.Text(info.Body, "Id") is not { } serverId)
        {
            return StreamingResult<MediaServerIdentity>.Failed(StreamingStatus.Unavailable);
        }

        MediaServerResponse user = await GetAsync(
            credential,
            "Users/" + Uri.EscapeDataString(credential.UserId ?? string.Empty),
            cancellationToken);
        if (user.Outcome == MediaServerOutcome.NotFound)
        {
            // The user was removed from the server; the profile connects another one.
            return StreamingResult<MediaServerIdentity>.Failed(StreamingStatus.AuthorizationFailed);
        }

        if (user.Outcome != MediaServerOutcome.Ok)
        {
            return MediaServerResults.Failed<MediaServerIdentity>(user);
        }

        return StreamingResult<MediaServerIdentity>.Done(new MediaServerIdentity(
            MediaServerJson.Text(info.Body, "ServerName") ?? Kind.ToString(),
            serverId,
            MediaServerJson.Text(user.Body, "Name") ?? credential.UserName,
            credential.UserId,
            credential.Secret));
    }

    public async Task<StreamingResult<MediaServerPlaylistPage>> ListPlaylistsAsync(
        MediaServerCredential credential,
        int offset,
        int limit,
        CancellationToken cancellationToken)
    {
        string query = string.Create(
            CultureInfo.InvariantCulture,
            $"IncludeItemTypes=Playlist&Recursive=true&SortBy=SortName&SortOrder=Ascending&Fields=ChildCount"
                + $"&StartIndex={offset}&Limit={limit}");
        MediaServerResponse response = await GetAsync(credential, ItemsPath(credential) + query, cancellationToken);
        if (response.Outcome != MediaServerOutcome.Ok)
        {
            return MediaServerResults.Failed<MediaServerPlaylistPage>(response);
        }

        JsonElement[] items = [.. MediaServerJson.Items(response.Body, "Items")];
        List<MediaServerPlaylist> playlists = [.. items
            .Where(item => MediaServerJson.Text(item, "MediaType") is null or "Audio")
            .Select(item => MediaServerJson.Text(item, "Id") is { } id
                ? new MediaServerPlaylist(
                    id,
                    MediaServerJson.Text(item, "Name") ?? string.Empty,
                    MediaServerJson.Count(item, "ChildCount"))
                : null)
            .OfType<MediaServerPlaylist>()];
        int? total = MediaServerJson.Count(response.Body, "TotalRecordCount");
        return StreamingResult<MediaServerPlaylistPage>.Done(new MediaServerPlaylistPage(
            playlists,
            total is { } all ? offset + items.Length < all : items.Length >= limit));
    }

    public async Task<StreamingResult<MediaServerPlaylistSongs>> ReadPlaylistAsync(
        MediaServerCredential credential,
        string playlistId,
        int maxSongs,
        CancellationToken cancellationToken)
    {
        string id = Uri.EscapeDataString(playlistId);
        string user = Uri.EscapeDataString(credential.UserId ?? string.Empty);
        MediaServerResponse playlist = await GetAsync(
            credential,
            Kind == MediaServerKind.Emby ? $"Users/{user}/Items/{id}" : $"Items/{id}?UserId={user}",
            cancellationToken);
        if (playlist.Outcome != MediaServerOutcome.Ok)
        {
            return MediaServerResults.Failed<MediaServerPlaylistSongs>(playlist);
        }

        if (MediaServerJson.Text(playlist.Body, "Type") is not (null or "Playlist"))
        {
            return StreamingResult<MediaServerPlaylistSongs>.Failed(StreamingStatus.NotFound);
        }

        List<MediaServerSong> songs = [];
        for (int start = 0; ;)
        {
            MediaServerResponse page = await GetAsync(
                credential,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Playlists/{id}/Items?UserId={user}&Fields=Path&StartIndex={start}&Limit={PageSize}"),
                cancellationToken);
            if (page.Outcome != MediaServerOutcome.Ok)
            {
                return MediaServerResults.Failed<MediaServerPlaylistSongs>(page);
            }

            JsonElement[] items = [.. MediaServerJson.Items(page.Body, "Items")];
            songs.AddRange(items.Select(SongOf).OfType<MediaServerSong>());
            start += items.Length;
            if (songs.Count > maxSongs || start > MediaServerLimits.MaxPlaylistEntries)
            {
                return StreamingResult<MediaServerPlaylistSongs>.Done(
                    new MediaServerPlaylistSongs(string.Empty, [], true));
            }

            int? total = MediaServerJson.Count(page.Body, "TotalRecordCount");
            bool last = total is { } all ? start >= all : items.Length < PageSize;
            if (items.Length == 0 || items.Length > PageSize || last)
            {
                break;
            }
        }

        return StreamingResult<MediaServerPlaylistSongs>.Done(new MediaServerPlaylistSongs(
            MediaServerJson.Text(playlist.Body, "Name") ?? string.Empty,
            songs,
            false));
    }

    private static MediaServerSong? SongOf(JsonElement item)
    {
        if (MediaServerJson.Text(item, "Type") is not (null or "Audio")
            || MediaServerJson.Text(item, "Id") is not { } id
            || MediaServerJson.Text(item, "Name") is not { } title)
        {
            return null;
        }

        IReadOnlyList<string> found = MediaServerJson.Names(MediaServerJson.Items(item, "Artists")
            .Select(name => name.ValueKind == JsonValueKind.String ? name.GetString() : null));
        if (found.Count == 0)
        {
            found = MediaServerJson.Names([MediaServerJson.Text(item, "AlbumArtist")]);
        }

        JsonElement userData = MediaServerJson.Child(item, "UserData") ?? MediaServerResponse.EmptyBody;
        return new MediaServerSong(
            id,
            title,
            found,
            MediaServerJson.Text(item, "Album"),
            MediaServerJson.Number(item, "RunTimeTicks") is { } ticks and > 0 ? TimeSpan.FromTicks(ticks) : null,
            MediaServerJson.Text(item, "Path"),
            null,
            MediaServerJson.Count(userData, "PlayCount") ?? 0,
            MediaServerJson.Date(userData, "LastPlayedDate"));
    }

    private string ItemsPath(MediaServerCredential credential)
    {
        string user = Uri.EscapeDataString(credential.UserId ?? string.Empty);
        return Kind == MediaServerKind.Emby ? $"Users/{user}/Items?" : $"Items?UserId={user}&";
    }

    private Task<MediaServerResponse> GetAsync(
        MediaServerCredential credential,
        string pathAndQuery,
        CancellationToken cancellationToken)
    {
        return GetAsync(credential.Address, credential.Secret, pathAndQuery, cancellationToken);
    }

    private Task<MediaServerResponse> GetAsync(
        Uri address,
        string key,
        string pathAndQuery,
        CancellationToken cancellationToken)
    {
        Dictionary<string, string> headers = Kind == MediaServerKind.Emby
            ? new() { ["X-Emby-Token"] = key }
            : new()
            {
                ["Authorization"] = "MediaBrowser Client=\"WaveMP\", Device=\"WaveMP\", "
                    + $"DeviceId=\"wavemp-server\", Version=\"1.0\", Token=\"{key}\"",
            };
        return http.GetAsync(Kind, new Uri(address, pathAndQuery), headers, cancellationToken);
    }
}
