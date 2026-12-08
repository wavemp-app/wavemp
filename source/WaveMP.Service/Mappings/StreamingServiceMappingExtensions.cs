using WaveMP.Core.StreamingServices.Spotify;
using WaveMP.Core.StreamingServices.Spotify.Models;
using WaveMP.Service.Dtos;

namespace WaveMP.Service.Mappings;

public static class StreamingServiceMappingExtensions
{
    public static SpotifyConnectionDto ToDto(this SpotifyConnectionState state)
    {
        return new SpotifyConnectionDto
        {
            Status = state.Status switch
            {
                SpotifyConnectionStatus.NotConfigured => SpotifyConnectionStatusDto.NotConfigured,
                SpotifyConnectionStatus.NotConnected => SpotifyConnectionStatusDto.NotConnected,
                SpotifyConnectionStatus.Connected => SpotifyConnectionStatusDto.Connected,
                SpotifyConnectionStatus.AuthorizationFailed => SpotifyConnectionStatusDto.AuthorizationFailed,
                _ => throw new ArgumentOutOfRangeException(nameof(state), state.Status, "Unknown status."),
            },
            AccountName = state.AccountName,
            Premium = state.Premium,
            ConnectedAt = state.ConnectedAt,
        };
    }

    public static SpotifyImageDto? ToDto(this SpotifyImage? image)
    {
        return image is null
            ? null
            : new SpotifyImageDto { Url = new Uri(image.Url), ThumbnailUrl = new Uri(image.ThumbnailUrl) };
    }

    public static SpotifyTrackDto ToDto(this SpotifyTrack track)
    {
        return new SpotifyTrackDto
        {
            Id = track.Id,
            Uri = track.Uri,
            Name = track.Name,
            Artists = track.Artists,
            Album = track.Album,
            DurationMilliseconds = (long)track.Duration.TotalMilliseconds,
            Image = track.Image.ToDto(),
            IsPlayable = track.IsPlayable,
            ExternalUrl = UrlOf(track.ExternalUrl),
        };
    }

    public static SpotifyPlaylistDto ToDto(this SpotifyPlaylist playlist)
    {
        return new SpotifyPlaylistDto
        {
            Id = playlist.Id,
            Uri = playlist.Uri,
            Name = playlist.Name,
            Owner = playlist.Owner,
            TrackCount = playlist.TrackCount,
            Image = playlist.Image.ToDto(),
            ExternalUrl = UrlOf(playlist.ExternalUrl),
        };
    }

    public static SpotifyAlbumDto ToDto(this SpotifyAlbum album)
    {
        return new SpotifyAlbumDto
        {
            Id = album.Id,
            Uri = album.Uri,
            Name = album.Name,
            Artists = album.Artists,
            TrackCount = album.TrackCount,
            Year = album.Year,
            Image = album.Image.ToDto(),
            ExternalUrl = UrlOf(album.ExternalUrl),
        };
    }

    public static SpotifyDeviceDto ToDto(this SpotifyDevice device)
    {
        return new SpotifyDeviceDto
        {
            Id = device.Id,
            Name = device.Name,
            Type = device.Type,
            IsActive = device.IsActive,
            IsRestricted = device.IsRestricted,
            VolumePercent = device.VolumePercent,
            SupportsVolume = device.SupportsVolume,
        };
    }

    public static SpotifyPlayerDto ToDto(this SpotifyPlayer player)
    {
        return new SpotifyPlayerDto
        {
            IsActive = player.IsActive,
            IsPlaying = player.IsPlaying,
            PositionMilliseconds = (long)player.Progress.TotalMilliseconds,
            Track = player.Track?.ToDto(),
            Device = player.Device?.ToDto(),
            ContextUri = player.ContextUri,
        };
    }

    public static PageDto<TDto> ToDto<TItem, TDto>(this SpotifyPage<TItem> page, Func<TItem, TDto> map)
    {
        return new PageDto<TDto>
        {
            Items = [.. page.Items.Select(map)],
            Offset = page.Offset,
            Limit = page.Limit,
            Total = page.Total,
        };
    }

    public static SpotifyCommand ToCommand(this SpotifyCommandDto command)
    {
        return new SpotifyCommand(
            command.Type switch
            {
                SpotifyCommandTypeDto.Play => SpotifyCommandType.Play,
                SpotifyCommandTypeDto.Pause => SpotifyCommandType.Pause,
                SpotifyCommandTypeDto.Next => SpotifyCommandType.Next,
                SpotifyCommandTypeDto.Previous => SpotifyCommandType.Previous,
                SpotifyCommandTypeDto.Seek => SpotifyCommandType.Seek,
                SpotifyCommandTypeDto.Volume => SpotifyCommandType.Volume,
                SpotifyCommandTypeDto.Transfer => SpotifyCommandType.Transfer,
                _ => throw new ArgumentOutOfRangeException(nameof(command), command.Type, "Unknown command."),
            },
            command.DeviceId,
            command.PositionMilliseconds is { } position ? TimeSpan.FromMilliseconds(position) : null,
            command.VolumePercent,
            command.ContextUri,
            command.TrackUris,
            command.OffsetUri,
            command.Play ?? false);
    }

    private static Uri? UrlOf(string? url)
    {
        return url is null ? null : new Uri(url);
    }
}
