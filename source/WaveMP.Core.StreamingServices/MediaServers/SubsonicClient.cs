using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using WaveMP.Core.StreamingServices.MediaServers.Models;
using WaveMP.Core.StreamingServices.Results;

namespace WaveMP.Core.StreamingServices.MediaServers;

/// <summary>
/// The Subsonic API (also OpenSubsonic, e.g. Navidrome) with the token method of the sign-in: user name, a random salt
/// and the MD5 of the password and the salt, so the password is neither sent nor stored. JSON answers
/// (<c>f=json</c>) of <c>ping</c>, <c>getPlaylists</c> and <c>getPlaylist</c>, whose entries name title, artist (or the
/// artists of OpenSubsonic), album, duration in seconds, path, and for the user the rating in stars
/// (<c>userRating</c>), the plays (<c>playCount</c>) and the last play (<c>played</c>, OpenSubsonic).
/// </summary>
internal sealed class SubsonicClient(MediaServerHttp http) : IMediaServerClient
{
    /// <summary>
    /// The version of the API WaveMP speaks; every method it calls exists since 1.0.
    /// </summary>
    public const string ApiVersion = "1.16.1";

    public MediaServerKind Kind => MediaServerKind.Subsonic;

    public async Task<MediaServerSignIn> SignInAsync(
        Uri address,
        MediaServerLogin login,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(login);
        if (login.UserName is not { Length: > 0 } userName)
        {
            return MediaServerSignIn.Of(MediaServerConnectStatus.Rejected);
        }

        string salt = RandomNumberGenerator.GetHexString(16, lowercase: true);
        string token = TokenOf(login.Secret, salt);
        Answer ping = await CallAsync(address, userName.Trim(), token, salt, "ping", string.Empty, cancellationToken);
        switch (ping.Status)
        {
            case StreamingStatus.Done:
                break;
            case StreamingStatus.AuthorizationFailed:
            case StreamingStatus.Restricted:
                return MediaServerSignIn.Of(ping.Unsupported
                    ? MediaServerConnectStatus.Unsupported
                    : MediaServerConnectStatus.Rejected);
            default:
                return MediaServerSignIn.Of(MediaServerConnectStatus.Unavailable);
        }

        return new MediaServerSignIn(
            MediaServerConnectStatus.Connected,
            new MediaServerIdentity(
                ServerNameOf(ping.Body),
                ServerIdOf(address, userName.Trim()),
                userName.Trim(),
                null,
                token,
                salt));
    }

    public async Task<StreamingResult<MediaServerIdentity>> CheckAsync(
        MediaServerCredential credential,
        CancellationToken cancellationToken)
    {
        Answer ping = await CallAsync(credential, "ping", string.Empty, cancellationToken);
        return ping.Status == StreamingStatus.Done
            ? StreamingResult<MediaServerIdentity>.Done(new MediaServerIdentity(
                ServerNameOf(ping.Body),
                ServerIdOf(credential.Address, credential.UserName ?? string.Empty),
                credential.UserName,
                null,
                credential.Secret,
                credential.Salt))
            : ping.As<MediaServerIdentity>();
    }

    public async Task<StreamingResult<MediaServerPlaylistPage>> ListPlaylistsAsync(
        MediaServerCredential credential,
        int offset,
        int limit,
        CancellationToken cancellationToken)
    {
        Answer answer = await CallAsync(credential, "getPlaylists", string.Empty, cancellationToken);
        if (answer.Status != StreamingStatus.Done)
        {
            return answer.As<MediaServerPlaylistPage>();
        }

        // getPlaylists has no paging; the page is cut here.
        JsonElement playlists = MediaServerJson.Child(answer.Body, "playlists") ?? MediaServerResponse.EmptyBody;
        List<MediaServerPlaylist> all = [.. MediaServerJson.Items(playlists, "playlist")
            .Select(item => MediaServerJson.Text(item, "id") is { } id
                ? new MediaServerPlaylist(
                    id,
                    MediaServerJson.Text(item, "name") ?? string.Empty,
                    MediaServerJson.Count(item, "songCount"),
                    MediaServerJson.Text(item, "owner"))
                : null)
            .OfType<MediaServerPlaylist>()];
        return StreamingResult<MediaServerPlaylistPage>.Done(new MediaServerPlaylistPage(
            [.. all.Skip(offset).Take(limit)],
            offset + limit < all.Count));
    }

    public async Task<StreamingResult<MediaServerPlaylistSongs>> ReadPlaylistAsync(
        MediaServerCredential credential,
        string playlistId,
        int maxSongs,
        CancellationToken cancellationToken)
    {
        Answer answer = await CallAsync(
            credential,
            "getPlaylist",
            "&id=" + Uri.EscapeDataString(playlistId),
            cancellationToken);
        if (answer.Status != StreamingStatus.Done)
        {
            return answer.As<MediaServerPlaylistSongs>();
        }

        if (MediaServerJson.Child(answer.Body, "playlist") is not { ValueKind: JsonValueKind.Object } playlist)
        {
            return StreamingResult<MediaServerPlaylistSongs>.Failed(StreamingStatus.NotFound);
        }

        JsonElement[] entries = [.. MediaServerJson.Items(playlist, "entry")];
        List<MediaServerSong> songs = [.. entries.Select(SongOf).OfType<MediaServerSong>()];
        bool tooLarge = songs.Count > maxSongs || entries.Length > MediaServerLimits.MaxPlaylistEntries;
        return StreamingResult<MediaServerPlaylistSongs>.Done(tooLarge
            ? new MediaServerPlaylistSongs(string.Empty, [], true)
            : new MediaServerPlaylistSongs(MediaServerJson.Text(playlist, "name") ?? string.Empty, songs, false));
    }

    /// <summary>
    /// md5(password + salt) as lower-case hex, as the token method of the Subsonic API defines it.
    /// </summary>
    public static string TokenOf(string password, string salt)
    {
        // The Subsonic API prescribes MD5 for the token; the random salt makes it differ per connection.
#pragma warning disable CA5351
        return Convert.ToHexStringLower(MD5.HashData(Encoding.UTF8.GetBytes(password + salt)));
#pragma warning restore CA5351
    }

    private static MediaServerSong? SongOf(JsonElement entry)
    {
        if (MediaServerJson.Flag(entry, "isVideo")
            || MediaServerJson.Flag(entry, "isDir")
            || MediaServerJson.Text(entry, "type") is not (null or "music")
            || MediaServerJson.Text(entry, "id") is not { } id
            || MediaServerJson.Text(entry, "title") is not { } title)
        {
            return null;
        }

        IReadOnlyList<string> artists = MediaServerJson.Names(MediaServerJson.Items(entry, "artists")
            .Select(artist => MediaServerJson.Text(artist, "name")));
        if (artists.Count == 0)
        {
            artists = MediaServerJson.Names([MediaServerJson.Text(entry, "artist")]);
        }

        return new MediaServerSong(
            id,
            title,
            artists,
            MediaServerJson.Text(entry, "album"),
            MediaServerJson.Number(entry, "duration") is { } seconds and > 0 ? TimeSpan.FromSeconds(seconds) : null,
            MediaServerJson.Text(entry, "path"),
            MediaServerJson.Number(entry, "userRating") is { } rating and >= 1 and <= 5 ? (int)rating : null,
            MediaServerJson.Count(entry, "playCount"),
            MediaServerJson.Date(entry, "played"));
    }

    private static string ServerNameOf(JsonElement body)
    {
        return MediaServerJson.Text(body, "type") is { } type ? type : "Subsonic";
    }

    /// <summary>
    /// The server names no id of its own: its address and the user stand for it.
    /// </summary>
    private static string ServerIdOf(Uri address, string userName)
    {
        return address.AbsoluteUri.ToLowerInvariant() + "\n" + userName.ToLowerInvariant();
    }

    private Task<Answer> CallAsync(
        MediaServerCredential credential,
        string method,
        string query,
        CancellationToken cancellationToken)
    {
        return CallAsync(
            credential.Address,
            credential.UserName ?? string.Empty,
            credential.Secret,
            credential.Salt ?? string.Empty,
            method,
            query,
            cancellationToken);
    }

    private async Task<Answer> CallAsync(
        Uri address,
        string userName,
        string token,
        string salt,
        string method,
        string query,
        CancellationToken cancellationToken)
    {
        string auth = $"u={Uri.EscapeDataString(userName)}&t={token}&s={salt}"
            + $"&v={ApiVersion}&c=WaveMP&f=json";
        MediaServerResponse response = await http.GetAsync(
            Kind,
            new Uri(address, $"rest/{method}.view?{auth}{query}"),
            new Dictionary<string, string>(),
            cancellationToken);
        if (response.Outcome != MediaServerOutcome.Ok)
        {
            StreamingResult<bool> failed = MediaServerResults.Failed<bool>(response);
            return new Answer(failed.Status, MediaServerResponse.EmptyBody, false, failed.RetryAfter);
        }

        if (MediaServerJson.Child(response.Body, "subsonic-response") is not { ValueKind: JsonValueKind.Object } body)
        {
            return new Answer(StreamingStatus.Unavailable, MediaServerResponse.EmptyBody, false);
        }

        if (MediaServerJson.Text(body, "status") == "ok")
        {
            return new Answer(StreamingStatus.Done, body, false);
        }

        JsonElement error = MediaServerJson.Child(body, "error") ?? MediaServerResponse.EmptyBody;
        long? code = MediaServerJson.Number(error, "code");
        return new Answer(
            code switch
            {
                40 or 41 or 42 or 44 => StreamingStatus.AuthorizationFailed,
                50 => StreamingStatus.Restricted,
                70 => StreamingStatus.NotFound,
                _ => StreamingStatus.Unavailable,
            },
            MediaServerResponse.EmptyBody,
            code is 41 or 42);
    }

    /// <summary>
    /// An answer of the API.
    /// </summary>
    /// <param name="Status">Done, or what failed.</param>
    /// <param name="Body">The content of <c>subsonic-response</c>.</param>
    /// <param name="Unsupported">Whether the server does not support the token method (codes 41 and 42).</param>
    /// <param name="RetryAfter">The wait a server that limits the requests asked for.</param>
    private sealed record Answer(
        StreamingStatus Status,
        JsonElement Body,
        bool Unsupported,
        TimeSpan? RetryAfter = null)
    {
        public StreamingResult<T> As<T>()
        {
            return StreamingResult<T>.Failed(Status, RetryAfter);
        }
    }
}
