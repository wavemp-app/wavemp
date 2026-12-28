using WaveMP.Core.SearchLinks.Links;
using WaveMP.Core.Settings.Groups;
using WaveMP.Core.Settings.Validations;
using WaveMP.Service.Dtos;

namespace WaveMP.Service.Mappings;

public static class SearchServiceMappingExtensions
{
    public static SearchServiceSettingsDto ToDto(this SearchServiceSettings settings)
    {
        return new SearchServiceSettingsDto { Services = [.. settings.Services.Select(ToDto)] };
    }

    public static SearchServiceEntryDto ToDto(this SearchServiceEntry entry)
    {
        return new SearchServiceEntryDto
        {
            Service = entry.Service.ToDto(),
            Name = entry.Name,
            UrlTemplate = entry.UrlTemplate,
            Hidden = entry.Hidden,
        };
    }

    /// <summary>
    /// The command of the request; an entry that is null must be rejected before.
    /// </summary>
    public static UpdateSearchServiceSettingsCommand ToCommand(this UpdateSearchServiceSettingsDto request)
    {
        return new UpdateSearchServiceSettingsCommand(request.Services?
            .Select(entry => new SearchServiceEntry
            {
                Service = entry!.Service.ToEntity(),
                Name = entry.Name,
                UrlTemplate = entry.UrlTemplate,
                Hidden = entry.Hidden,
            })
            .ToList());
    }

    public static SearchLinksDto ToDto(this SearchLinkSet links)
    {
        return new SearchLinksDto
        {
            Query = links.Query,
            Links = [.. links.Links.Select(link => new SearchLinkDto
            {
                Service = link.Service.ToDto(),
                Name = link.Name,
                Url = link.Url,
            })],
        };
    }

    /// <summary>
    /// The key of a validation error in <see cref="UpdateSearchServiceSettingsDto"/>: <c>services</c> or e.g.
    /// <c>services[2].urlTemplate</c>.
    /// </summary>
    public static string ToJsonName(this SearchServiceSettingsValidationError error)
    {
        string field = error.Field switch
        {
            SearchServiceSettingsField.Services => string.Empty,
            SearchServiceSettingsField.Service => "service",
            SearchServiceSettingsField.Name => "name",
            SearchServiceSettingsField.UrlTemplate => "urlTemplate",
            _ => throw new ArgumentOutOfRangeException(nameof(error), error.Field, "Unknown field."),
        };
        return error.Index is { } index && field.Length > 0 ? $"services[{index}].{field}" : "services";
    }

    public static SearchServiceDto ToDto(this SearchService service)
    {
        return service switch
        {
            SearchService.YouTube => SearchServiceDto.YouTube,
            SearchService.YouTubeMusic => SearchServiceDto.YouTubeMusic,
            SearchService.AppleMusic => SearchServiceDto.AppleMusic,
            SearchService.AmazonMusic => SearchServiceDto.AmazonMusic,
            SearchService.Spotify => SearchServiceDto.Spotify,
            SearchService.Deezer => SearchServiceDto.Deezer,
            SearchService.Tidal => SearchServiceDto.Tidal,
            SearchService.Qobuz => SearchServiceDto.Qobuz,
            SearchService.Bandcamp => SearchServiceDto.Bandcamp,
            SearchService.MusicBrainz => SearchServiceDto.MusicBrainz,
            SearchService.Discogs => SearchServiceDto.Discogs,
            SearchService.Custom => SearchServiceDto.Custom,
            _ => throw new ArgumentOutOfRangeException(nameof(service), service, "Unknown service."),
        };
    }

    public static SearchService ToEntity(this SearchServiceDto service)
    {
        return service switch
        {
            SearchServiceDto.YouTube => SearchService.YouTube,
            SearchServiceDto.YouTubeMusic => SearchService.YouTubeMusic,
            SearchServiceDto.AppleMusic => SearchService.AppleMusic,
            SearchServiceDto.AmazonMusic => SearchService.AmazonMusic,
            SearchServiceDto.Spotify => SearchService.Spotify,
            SearchServiceDto.Deezer => SearchService.Deezer,
            SearchServiceDto.Tidal => SearchService.Tidal,
            SearchServiceDto.Qobuz => SearchService.Qobuz,
            SearchServiceDto.Bandcamp => SearchService.Bandcamp,
            SearchServiceDto.MusicBrainz => SearchService.MusicBrainz,
            SearchServiceDto.Discogs => SearchService.Discogs,
            SearchServiceDto.Custom => SearchService.Custom,
            _ => throw new ArgumentOutOfRangeException(nameof(service), service, "Unknown service."),
        };
    }
}
