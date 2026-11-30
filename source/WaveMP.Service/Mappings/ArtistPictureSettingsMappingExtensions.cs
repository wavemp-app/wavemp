using WaveMP.Core.Settings.Groups;
using WaveMP.Service.Dtos;

namespace WaveMP.Service.Mappings;

public static class ArtistPictureSettingsMappingExtensions
{
    /// <summary>
    /// The settings for the API, with whether an API key of fanart.tv is set in the settings of services, never the
    /// key.
    /// </summary>
    public static ArtistPictureSettingsDto ToDto(this ArtistPictureSettings settings, bool fanartTvApiKeySet)
    {
        return new ArtistPictureSettingsDto
        {
            OnlineLookupEnabled = settings.OnlineLookupEnabled,
            FanartTvApiKeySet = fanartTvApiKeySet,
        };
    }

    public static UpdateArtistPictureSettingsCommand ToCommand(this UpdateArtistPictureSettingsDto request)
    {
        return new UpdateArtistPictureSettingsCommand(request.OnlineLookupEnabled);
    }
}
