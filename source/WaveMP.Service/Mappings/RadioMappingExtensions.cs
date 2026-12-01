using WaveMP.Core.Radio.Stations;
using WaveMP.Data.Projections;
using WaveMP.Service.Dtos;

namespace WaveMP.Service.Mappings;

public static class RadioMappingExtensions
{
    public static RadioStation ToStation(this RadioStationDto dto)
    {
        RadioStationKind kind = dto.Kind switch
        {
            RadioStationKindDto.Personal => RadioStationKind.Personal,
            RadioStationKindDto.Genre => RadioStationKind.Genre,
            RadioStationKindDto.Mood => RadioStationKind.Mood,
            RadioStationKindDto.Artist => RadioStationKind.Artist,
            RadioStationKindDto.Album => RadioStationKind.Album,
            RadioStationKindDto.Track => RadioStationKind.Track,
            _ => throw new ArgumentOutOfRangeException(nameof(dto), dto.Kind, null),
        };
        return kind == RadioStationKind.Personal ? RadioStation.Personal : new RadioStation(kind, dto.SeedId);
    }

    public static RadioStationsDto ToDto(this RadioStationsRow row)
    {
        return new RadioStationsDto
        {
            Genres = [.. row.Genres.Select(genre => genre.ToDto(RadioStationKindDto.Genre))],
            Moods = [.. row.Moods.Select(mood => mood.ToDto(RadioStationKindDto.Mood))],
            Artists = [.. row.Artists.Select(artist => artist.ToDto(RadioStationKindDto.Artist))],
        };
    }

    private static RadioStationOptionDto ToDto(this RadioStationRow row, RadioStationKindDto kind)
    {
        return new RadioStationOptionDto
        {
            Kind = kind,
            Id = row.Id,
            Name = row.Name,
            TrackCount = row.TrackCount,
        };
    }
}
