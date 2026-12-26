using System.Globalization;
using System.Text.Json;
using WaveMP.Core.StreamingServices.MediaServers.Models;
using WaveMP.Core.StreamingServices.Results;

namespace WaveMP.Core.StreamingServices.MediaServers;

/// <summary>
/// The API of Plex Media Server with the token of an account (header <c>X-Plex-Token</c>) and JSON answers: the
/// server (<c>/</c>, with its name and machine identifier), its audio playlists (<c>/playlists?playlistType=audio</c>)
/// and their items (<c>/playlists/{id}/items</c>), paged with <c>X-Plex-Container-Start</c> and
/// <c>X-Plex-Container-Size</c>. A track names its artist (<c>originalTitle</c>, else the album artist
/// <c>grandparentTitle</c>), album (<c>parentTitle</c>), duration in milliseconds, the file of its first part, and for
/// the account its rating from 0 to 10 (<c>userRating</c>, two per star), plays (<c>viewCount</c>) and last play
/// (<c>lastViewedAt</c>, Unix seconds).
/// </summary>
internal sealed class PlexClient(MediaServerHttp http) : IMediaServerClient
{
    /// <summary>
    /// Items per page of a playlist.
    /// </summary>
    public const int PageSize = 200;

    public MediaServerKind Kind => MediaServerKind.Plex;

    public async Task<MediaServerSignIn> SignInAsync(
        Uri address,
        MediaServerLogin login,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(login);
        MediaServerResponse response = await GetAsync(address, login.Secret, string.Empty, cancellationToken);
        if (response.Outcome != MediaServerOutcome.Ok)
        {
            return MediaServerSignIn.Of(response.Outcome);
        }

        return IdentityOf(response.Body, login.Secret) is { } identity
            ? new MediaServerSignIn(MediaServerConnectStatus.Connected, identity)
            : MediaServerSignIn.Of(MediaServerConnectStatus.Unavailable);
    }

    public async Task<StreamingResult<MediaServerIdentity>> CheckAsync(
        MediaServerCredential credential,
        CancellationToken cancellationToken)
    {
        MediaServerResponse response = await GetAsync(credential, string.Empty, cancellationToken);
        if (response.Outcome != MediaServerOutcome.Ok)
        {
            return MediaServerResults.Failed<MediaServerIdentity>(response);
        }

        return IdentityOf(response.Body, credential.Secret) is { } identity
            ? StreamingResult<MediaServerIdentity>.Done(identity)
            : StreamingResult<MediaServerIdentity>.Failed(StreamingStatus.Unavailable);
    }

    public async Task<StreamingResult<MediaServerPlaylistPage>> ListPlaylistsAsync(
        MediaServerCredential credential,
        int offset,
        int limit,
        CancellationToken cancellationToken)
    {
        MediaServerResponse response = await GetAsync(
            credential,
            "playlists?playlistType=audio" + Paging(offset, limit),
            cancellationToken);
        if (response.Outcome != MediaServerOutcome.Ok)
        {
            return MediaServerResults.Failed<MediaServerPlaylistPage>(response);
        }

        JsonElement container = ContainerOf(response.Body);
        List<MediaServerPlaylist> items = [.. MediaServerJson.Items(container, "Metadata")
            .Where(item => MediaServerJson.Text(item, "playlistType") is null or "audio")
            .Select(item => MediaServerJson.Text(item, "ratingKey") is { } id
                ? new MediaServerPlaylist(
                    id,
                    MediaServerJson.Text(item, "title") ?? string.Empty,
                    MediaServerJson.Count(item, "leafCount"))
                : null)
            .OfType<MediaServerPlaylist>()];
        return StreamingResult<MediaServerPlaylistPage>.Done(PageOf(items, offset, limit, container));
    }

    public async Task<StreamingResult<MediaServerPlaylistSongs>> ReadPlaylistAsync(
        MediaServerCredential credential,
        string playlistId,
        int maxSongs,
        CancellationToken cancellationToken)
    {
        string path = "playlists/" + Uri.EscapeDataString(playlistId);
        MediaServerResponse playlist = await GetAsync(credential, path, cancellationToken);
        if (playlist.Outcome != MediaServerOutcome.Ok)
        {
            return MediaServerResults.Failed<MediaServerPlaylistSongs>(playlist);
        }

        JsonElement? metadata = MediaServerJson.Items(ContainerOf(playlist.Body), "Metadata")
            .Select(item => (JsonElement?)item)
            .FirstOrDefault();
        if (metadata is not { } found || MediaServerJson.Text(found, "playlistType") is not (null or "audio"))
        {
            return StreamingResult<MediaServerPlaylistSongs>.Failed(StreamingStatus.NotFound);
        }

        List<MediaServerSong> songs = [];
        for (int start = 0; ;)
        {
            MediaServerResponse page = await GetAsync(
                credential,
                path + "/items?" + Paging(start, PageSize)[1..],
                cancellationToken);
            if (page.Outcome != MediaServerOutcome.Ok)
            {
                return MediaServerResults.Failed<MediaServerPlaylistSongs>(page);
            }

            JsonElement container = ContainerOf(page.Body);
            JsonElement[] items = [.. MediaServerJson.Items(container, "Metadata")];
            songs.AddRange(items.Select(SongOf).OfType<MediaServerSong>());
            start += items.Length;
            if (songs.Count > maxSongs || start > MediaServerLimits.MaxPlaylistEntries)
            {
                return StreamingResult<MediaServerPlaylistSongs>.Done(
                    new MediaServerPlaylistSongs(string.Empty, [], true));
            }

            int? total = MediaServerJson.Count(container, "totalSize");

            // A server that ignores the paging sends all items at once.
            bool last = total is { } all ? start >= all : items.Length < PageSize;
            if (items.Length == 0 || items.Length > PageSize || last)
            {
                break;
            }
        }

        return StreamingResult<MediaServerPlaylistSongs>.Done(new MediaServerPlaylistSongs(
            MediaServerJson.Text(found, "title") ?? string.Empty,
            songs,
            false));
    }

    /// <summary>
    /// The page of the playlists; a server that ignores the paging sends all of them, which are cut here.
    /// </summary>
    private static MediaServerPlaylistPage PageOf(
        List<MediaServerPlaylist> items,
        int offset,
        int limit,
        JsonElement container)
    {
        int size = MediaServerJson.Count(container, "size") ?? items.Count;
        if (size > limit)
        {
            return new MediaServerPlaylistPage([.. items.Skip(offset).Take(limit)], offset + limit < items.Count);
        }

        int? total = MediaServerJson.Count(container, "totalSize");
        return new MediaServerPlaylistPage(items, total is { } all ? offset + size < all : size >= limit);
    }

    private static MediaServerSong? SongOf(JsonElement item)
    {
        if (MediaServerJson.Text(item, "type") is not (null or "track")
            || MediaServerJson.Text(item, "ratingKey") is not { } id
            || MediaServerJson.Text(item, "title") is not { } title)
        {
            return null;
        }

        string? file = MediaServerJson.Items(item, "Media")
            .SelectMany(media => MediaServerJson.Items(media, "Part"))
            .Select(part => MediaServerJson.Text(part, "file"))
            .FirstOrDefault(path => path is not null);
        int? rating = MediaServerJson.Decimal(item, "userRating") is { } value and > 0
            ? Math.Clamp((int)Math.Round(value / 2, MidpointRounding.AwayFromZero), 1, 5)
            : null;
        DateTimeOffset? lastPlayed = MediaServerJson.Number(item, "lastViewedAt") is { } seconds and > 0
            ? DateTimeOffset.FromUnixTimeSeconds(Math.Min(seconds, 253_402_300_799))
            : null;
        return new MediaServerSong(
            id,
            title,
            MediaServerJson.Names([
                MediaServerJson.Text(item, "originalTitle") ?? MediaServerJson.Text(item, "grandparentTitle"),
            ]),
            MediaServerJson.Text(item, "parentTitle"),
            MediaServerJson.Number(item, "duration") is { } milliseconds and > 0
                ? TimeSpan.FromMilliseconds(milliseconds)
                : null,
            file,
            rating,
            MediaServerJson.Count(item, "viewCount") ?? 0,
            lastPlayed);
    }

    private static MediaServerIdentity? IdentityOf(JsonElement body, string token)
    {
        JsonElement container = ContainerOf(body);
        return MediaServerJson.Text(container, "machineIdentifier") is { } machine
            ? new MediaServerIdentity(
                MediaServerJson.Text(container, "friendlyName") ?? "Plex",
                machine,
                null,
                null,
                token)
            : null;
    }

    private static JsonElement ContainerOf(JsonElement body)
    {
        return MediaServerJson.Child(body, "MediaContainer") ?? MediaServerResponse.EmptyBody;
    }

    private static string Paging(int start, int size)
    {
        return string.Create(
            CultureInfo.InvariantCulture,
            $"&X-Plex-Container-Start={start}&X-Plex-Container-Size={size}");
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
        string token,
        string pathAndQuery,
        CancellationToken cancellationToken)
    {
        return http.GetAsync(
            Kind,
            new Uri(address, pathAndQuery),
            new Dictionary<string, string>
            {
                ["X-Plex-Token"] = token,
                ["X-Plex-Product"] = "WaveMP",
                ["X-Plex-Client-Identifier"] = "wavemp-server",
            },
            cancellationToken);
    }
}
