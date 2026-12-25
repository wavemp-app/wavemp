using WaveMP.Core.StreamingServices.YouTube;
using WaveMP.Service.Dtos;

namespace WaveMP.Service.Mappings;

public static class YouTubeMappingExtensions
{
    public static YouTubeConnectionDto ToDto(this YouTubeConnectionState state)
    {
        return new YouTubeConnectionDto
        {
            Status = state.Status switch
            {
                YouTubeConnectionStatus.NotConfigured => YouTubeConnectionStatusDto.NotConfigured,
                YouTubeConnectionStatus.NotConnected => YouTubeConnectionStatusDto.NotConnected,
                YouTubeConnectionStatus.Connected => YouTubeConnectionStatusDto.Connected,
                YouTubeConnectionStatus.AuthorizationFailed => YouTubeConnectionStatusDto.AuthorizationFailed,
                _ => throw new ArgumentOutOfRangeException(nameof(state), state.Status, "Unknown status."),
            },
            AccountName = state.AccountName,
            ConnectedAt = state.ConnectedAt,
        };
    }
}
