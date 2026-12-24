using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using WaveMP.Core.StreamingServices.Results;
using WaveMP.Core.StreamingServices.Spotify.Models;

namespace WaveMP.Core.StreamingServices.Spotify;

internal sealed class SpotifyRemote(SpotifyAccess access, ISpotifyApiClient api) : ISpotifyRemote
{
    public Task<StreamingResult<SpotifyAccount>> GetAccountAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return CallAsync(userId, HttpMethod.Get, "me", null, SpotifyJson.ReadAccount, cancellationToken);
    }

    public Task<StreamingResult<SpotifyPlayer>> GetPlayerAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        // Without a device Spotify answers 204 without content, which reads as inactive.
        return CallAsync(
            userId,
            HttpMethod.Get,
            "me/player?additional_types=track,episode",
            null,
            SpotifyJson.ReadPlayer,
            cancellationToken);
    }

    public Task<StreamingResult<IReadOnlyList<SpotifyDevice>>> GetDevicesAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return CallAsync(
            userId,
            HttpMethod.Get,
            "me/player/devices",
            null,
            SpotifyJson.ReadDevices,
            cancellationToken);
    }

    public Task<StreamingResult<SpotifyPage<SpotifyPlaylist>>> GetPlaylistsAsync(
        Guid userId,
        int offset,
        int limit,
        CancellationToken cancellationToken = default)
    {
        return CallAsync(
            userId,
            HttpMethod.Get,
            $"me/playlists?{Paging(offset, limit)}",
            null,
            root => SpotifyJson.ReadPage(root, SpotifyJson.ReadPlaylist),
            cancellationToken);
    }

    public Task<StreamingResult<SpotifyPlaylist>> GetPlaylistAsync(
        Guid userId,
        string playlistId,
        CancellationToken cancellationToken = default)
    {
        // Only the values a list of playlists shows, not the first page of its songs.
        return CallAsync(
            userId,
            HttpMethod.Get,
            $"playlists/{Uri.EscapeDataString(playlistId)}"
                + "?fields=" + Uri.EscapeDataString("id,uri,name,owner(id,display_name),collaborative,images"),
            null,
            SpotifyJson.ReadPlaylist,
            cancellationToken);
    }

    public Task<StreamingResult<SpotifyPage<SpotifyTrack>>> GetPlaylistTracksAsync(
        Guid userId,
        string playlistId,
        int offset,
        int limit,
        CancellationToken cancellationToken = default)
    {
        return CallAsync(
            userId,
            HttpMethod.Get,
            $"playlists/{Uri.EscapeDataString(playlistId)}/items?{Paging(offset, limit)}"
                + "&additional_types=track,episode",
            null,
            root => SpotifyJson.ReadPage(root, SpotifyJson.ReadEntry),
            cancellationToken);
    }

    public Task<StreamingResult<SpotifyPage<SpotifyTrack>>> GetPlaylistSongsAsync(
        Guid userId,
        string playlistId,
        int offset,
        int limit,
        CancellationToken cancellationToken = default)
    {
        return CallAsync(
            userId,
            HttpMethod.Get,
            $"playlists/{Uri.EscapeDataString(playlistId)}/items?{Paging(offset, limit)}",
            null,
            root => SpotifyJson.ReadPage(root, SpotifyJson.ReadImportEntry),
            cancellationToken);
    }

    public Task<StreamingResult<SpotifyPage<SpotifyTrack>>> GetSavedTracksAsync(
        Guid userId,
        int offset,
        int limit,
        CancellationToken cancellationToken = default)
    {
        return CallAsync(
            userId,
            HttpMethod.Get,
            $"me/tracks?{Paging(offset, limit)}",
            null,
            root => SpotifyJson.ReadPage(root, SpotifyJson.ReadEntry),
            cancellationToken);
    }

    public Task<StreamingResult<SpotifyPage<SpotifyAlbum>>> GetSavedAlbumsAsync(
        Guid userId,
        int offset,
        int limit,
        CancellationToken cancellationToken = default)
    {
        return CallAsync(
            userId,
            HttpMethod.Get,
            $"me/albums?{Paging(offset, limit)}",
            null,
            root => SpotifyJson.ReadPage(root, SpotifyJson.ReadSavedAlbum),
            cancellationToken);
    }

    public async Task<StreamingResult<SpotifyPage<SpotifyTrack>>> GetAlbumTracksAsync(
        Guid userId,
        string albumId,
        int offset,
        int limit,
        CancellationToken cancellationToken = default)
    {
        // The album itself, because the songs of an album carry neither its name nor its artwork.
        StreamingResult<SpotifyAlbum> album = await CallAsync(
            userId,
            HttpMethod.Get,
            $"albums/{Uri.EscapeDataString(albumId)}",
            null,
            SpotifyJson.ReadAlbum,
            cancellationToken);
        if (!album.IsDone)
        {
            return album.As<SpotifyPage<SpotifyTrack>>();
        }

        StreamingResult<SpotifyPage<SpotifyTrack>> tracks = await CallAsync(
            userId,
            HttpMethod.Get,
            $"albums/{Uri.EscapeDataString(albumId)}/tracks?{Paging(offset, limit)}",
            null,
            root => SpotifyJson.ReadPage(root, SpotifyJson.ReadTrack),
            cancellationToken);
        if (!tracks.IsDone)
        {
            return tracks;
        }

        SpotifyAlbum found = album.Value;
        return StreamingResult<SpotifyPage<SpotifyTrack>>.Done(tracks.Value with
        {
            Items = [.. tracks.Value.Items.Select(track => track with
            {
                Album = track.Album ?? found.Name,
                Image = track.Image ?? found.Image,
            })],
        });
    }

    public Task<StreamingResult<StreamingDone>> SendAsync(
        Guid userId,
        SpotifyCommand command,
        CancellationToken cancellationToken = default)
    {
        string device = command.DeviceId is { } id ? $"device_id={Uri.EscapeDataString(id)}" : string.Empty;
        (HttpMethod method, string path, object? body) = command.Type switch
        {
            SpotifyCommandType.Play => (HttpMethod.Put, Query("me/player/play", device), BodyOf(command)),
            SpotifyCommandType.Pause => (HttpMethod.Put, Query("me/player/pause", device), null),
            SpotifyCommandType.Next => (HttpMethod.Post, Query("me/player/next", device), null),
            SpotifyCommandType.Previous => (HttpMethod.Post, Query("me/player/previous", device), null),
            SpotifyCommandType.Seek => (
                HttpMethod.Put,
                Query(
                    "me/player/seek",
                    $"position_ms={Milliseconds(command.Position ?? TimeSpan.Zero)}",
                    device),
                null),
            SpotifyCommandType.Volume => (
                HttpMethod.Put,
                Query(
                    "me/player/volume",
                    $"volume_percent={Math.Clamp(command.VolumePercent ?? 0, 0, 100)}",
                    device),
                null),
            SpotifyCommandType.Transfer => (
                HttpMethod.Put,
                "me/player",
                (object?)new TransferBody([command.DeviceId ?? string.Empty], command.Play)),
            _ => throw new ArgumentOutOfRangeException(nameof(command), command.Type, "Unknown command."),
        };
        return CallAsync(userId, method, path, body, _ => StreamingDone.Instance, cancellationToken);
    }

    /// <summary>
    /// Sends a request with the access token of the profile. A token Spotify refuses is refreshed once; a fresh token
    /// that is refused as well marks the connection as failed.
    /// </summary>
    private async Task<StreamingResult<T>> CallAsync<T>(
        Guid userId,
        HttpMethod method,
        string path,
        object? body,
        Func<JsonElement, T?> read,
        CancellationToken cancellationToken)
        where T : class
    {
        StreamingResult<string> token = await access.GetAccessTokenAsync(userId, false, cancellationToken);
        if (!token.IsDone)
        {
            return token.As<T>();
        }

        SpotifyApiResponse response = await api.SendAsync(token.Value, method, path, body, cancellationToken);
        if (response.Outcome == SpotifyApiOutcome.Unauthorized)
        {
            token = await access.GetAccessTokenAsync(userId, true, cancellationToken);
            if (!token.IsDone)
            {
                return token.As<T>();
            }

            response = await api.SendAsync(token.Value, method, path, body, cancellationToken);
            if (response.Outcome == SpotifyApiOutcome.Unauthorized)
            {
                await access.FailAsync(userId, cancellationToken);
                return StreamingResult<T>.Failed(StreamingStatus.AuthorizationFailed);
            }
        }

        return response.Outcome switch
        {
            SpotifyApiOutcome.Ok => read(response.Body) is { } value
                ? StreamingResult<T>.Done(value)
                : StreamingResult<T>.Failed(StreamingStatus.Unavailable),
            SpotifyApiOutcome.PremiumRequired => StreamingResult<T>.Failed(StreamingStatus.PremiumRequired),
            SpotifyApiOutcome.Forbidden => StreamingResult<T>.Failed(StreamingStatus.Restricted),
            SpotifyApiOutcome.NoActiveDevice => StreamingResult<T>.Failed(StreamingStatus.NoActiveDevice),
            SpotifyApiOutcome.NotFound => StreamingResult<T>.Failed(StreamingStatus.NotFound),
            SpotifyApiOutcome.RateLimited => StreamingResult<T>.Failed(
                StreamingStatus.RateLimited,
                response.RetryAfter),
            _ => StreamingResult<T>.Failed(StreamingStatus.Unavailable),
        };
    }

    private static PlayBody? BodyOf(SpotifyCommand command)
    {
        if (command.ContextUri is null && (command.TrackUris is null || command.TrackUris.Count == 0))
        {
            // Continues where the playback was paused.
            return null;
        }

        return new PlayBody(
            command.ContextUri,
            command.ContextUri is null ? [.. command.TrackUris!.Take(ISpotifyRemote.MaxTrackUris)] : null,
            command.OffsetUri is { } uri ? new PlayOffset(uri) : null);
    }

    private static string Paging(int offset, int limit)
    {
        return string.Create(
            CultureInfo.InvariantCulture,
            $"offset={Math.Max(0, offset)}&limit={Math.Clamp(limit, 1, ISpotifyRemote.MaxPageSize)}");
    }

    private static string Query(string path, params string[] parameters)
    {
        string[] used = [.. parameters.Where(parameter => parameter.Length > 0)];
        return used.Length == 0 ? path : $"{path}?{string.Join('&', used)}";
    }

    private static long Milliseconds(TimeSpan position)
    {
        return (long)Math.Max(0, position.TotalMilliseconds);
    }

    private sealed record PlayBody(
        [property: JsonPropertyName("context_uri")]
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        string? ContextUri,
        [property: JsonPropertyName("uris")]
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        IReadOnlyList<string>? Uris,
        [property: JsonPropertyName("offset")]
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        PlayOffset? Offset);

    private sealed record PlayOffset([property: JsonPropertyName("uri")] string Uri);

    private sealed record TransferBody(
        [property: JsonPropertyName("device_ids")] IReadOnlyList<string> DeviceIds,
        [property: JsonPropertyName("play")] bool Play);
}
