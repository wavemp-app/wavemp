using WaveMP.Core.StreamingServices.MediaServers;
using WaveMP.Service.Dtos;

namespace WaveMP.Service.Mappings;

public static class MediaServerMappingExtensions
{
    public static MediaServerKind ToEntity(this MediaServerKindDto kind)
    {
        return kind switch
        {
            MediaServerKindDto.Plex => MediaServerKind.Plex,
            MediaServerKindDto.Jellyfin => MediaServerKind.Jellyfin,
            MediaServerKindDto.Emby => MediaServerKind.Emby,
            MediaServerKindDto.Subsonic => MediaServerKind.Subsonic,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown media server."),
        };
    }

    public static MediaServerKindDto ToDto(this MediaServerKind kind)
    {
        return kind switch
        {
            MediaServerKind.Plex => MediaServerKindDto.Plex,
            MediaServerKind.Jellyfin => MediaServerKindDto.Jellyfin,
            MediaServerKind.Emby => MediaServerKindDto.Emby,
            MediaServerKind.Subsonic => MediaServerKindDto.Subsonic,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown media server."),
        };
    }

    public static MediaServerDto ToDto(this MediaServerConnectionState state)
    {
        return new MediaServerDto
        {
            Kind = state.Kind.ToDto(),
            Status = state.Status switch
            {
                MediaServerConnectionStatus.NotConnected => MediaServerConnectionStatusDto.NotConnected,
                MediaServerConnectionStatus.Connected => MediaServerConnectionStatusDto.Connected,
                MediaServerConnectionStatus.AuthorizationFailed => MediaServerConnectionStatusDto.AuthorizationFailed,
                _ => throw new ArgumentOutOfRangeException(nameof(state), state.Status, "Unknown status."),
            },
            ServerName = state.ServerName,
            AccountName = state.AccountName,
            ConnectedAt = state.ConnectedAt,
            OffersRatings = state.OffersRatings,
            OffersPlayCounts = state.OffersPlayCounts,
        };
    }

    public static MediaServerStatisticsDto ToDto(this MediaServerStatistics statistics)
    {
        return new MediaServerStatisticsDto
        {
            OffersRatings = statistics.OffersRatings,
            OffersPlayCounts = statistics.OffersPlayCounts,
            RatingCount = statistics.RatingCount,
            NewRatingCount = statistics.NewRatingCount,
            PlayedSongCount = statistics.PlayedSongCount,
            PlayCount = statistics.PlayCount,
        };
    }

    public static PlaylistImportPreviewDto ToDto(this MediaServerImportPreview preview)
    {
        PlaylistImportPreviewDto playlists = preview.Preview.ToDto();
        return new PlaylistImportPreviewDto
        {
            Format = playlists.Format,
            Playlists = playlists.Playlists,
            Statistics = preview.Statistics.ToDto(),
        };
    }
}
